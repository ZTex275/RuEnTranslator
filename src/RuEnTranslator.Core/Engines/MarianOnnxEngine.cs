using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;
using RuEnTranslator.Core.Models;
using RuEnTranslator.Core.Services;

namespace RuEnTranslator.Core.Engines;

public sealed class MarianOnnxEngineOptions
{
    public int MaxNewTokens { get; set; } = 384;

    public int MaxSegmentChars { get; set; } = 350;

    public int IntraOpThreads { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    public bool EnableCaching { get; set; } = true;

    public int BeamSize { get; set; } = 3;

    public double LengthPenalty { get; set; } = 1.0;

    public double RepetitionPenalty { get; set; } = 1.1;
}

public sealed class MarianOnnxEngine : ITranslationEngine, IDisposable
{
    private readonly MarianModelPaths _paths;
    private readonly MarianOnnxEngineOptions _options;
    private readonly ILogger<MarianOnnxEngine>? _logger;
    private readonly object _initLock = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<string, string> _segmentCache = new(StringComparer.Ordinal);
    private readonly MarianConfig _config;

    private InferenceSession? _encoder;
    private InferenceSession? _decoder;
    private SentencePieceTokenizer? _sourceTokenizer;
    private SentencePieceTokenizer? _targetTokenizer;
    private Dictionary<string, int>? _tokenToId;
    private Dictionary<int, string>? _idToToken;
    private int _unknownTokenId = 1;
    private bool _decoderUsesCache;
    private string[] _pastInputNames = Array.Empty<string>();
    private string[] _presentOutputNames = Array.Empty<string>();
    private bool _initializationFailed;
    private bool _disposed;

    public MarianOnnxEngine(
        MarianModelPaths paths,
        MarianOnnxEngineOptions? options = null,
        ILogger<MarianOnnxEngine>? logger = null)
    {
        _paths = paths;
        _options = options ?? new MarianOnnxEngineOptions();
        _logger = logger;
        _config = paths.LoadConfig();
    }

    public string Id => $"marian-onnx-{_paths.DirectionId}";

    public string DisplayName => "Нейросеть Marian (офлайн)";

    public string? InitializationError { get; private set; }

    public Language SourceLanguage => _paths.SourceLanguage;

    public Language TargetLanguage => _paths.TargetLanguage;

    public bool IsAvailable => !_disposed && !_initializationFailed && _paths.IsComplete;

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRequest(request);

        var text = request.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return new TranslationResult
            {
                SourceText = text,
                TranslatedText = string.Empty,
                SourceLanguage = request.SourceLanguage,
                TargetLanguage = request.TargetLanguage,
                EngineName = DisplayName
            };
        }

        if (!IsAvailable)
        {
            throw new TranslationUnavailableException(
                $"Модель {_paths.DirectionId} не установлена или повреждена.");
        }

        var stopwatch = Stopwatch.StartNew();
        var warnings = new List<string>();

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();

            var prefix = _paths.Kind == MarianModelKind.EnglishToMulti
                ? $">>{request.TargetLanguage.ToOpusToken()}<<"
                : null;

            var preparedText = _paths.SourceLanguage == Language.English
                ? EnglishIdiomNormalizer.Normalize(text)
                : text;
            var lines = TextSegmenter.SplitIntoLines(preparedText);
            var translatedLines = new List<string>(lines.Count);

            foreach (var rawLine in lines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var line = NormalizeLine(rawLine);
                if (line.Length == 0)
                {
                    translatedLines.Add(string.Empty);
                    continue;
                }

                var sentences = TextSegmenter.SplitIntoSentences(line, _options.MaxSegmentChars);
                var translatedSentences = new List<string>(sentences.Count);
                foreach (var sentence in sentences)
                {
                    translatedSentences.Add(TranslateSegment(sentence, prefix, warnings));
                }

                translatedLines.Add(string.Join(' ', translatedSentences));
            }

            var result = string.Join('\n', translatedLines).Trim();
            stopwatch.Stop();

            return new TranslationResult
            {
                SourceText = text,
                TranslatedText = result,
                SourceLanguage = request.SourceLanguage,
                TargetLanguage = request.TargetLanguage,
                EngineName = DisplayName,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                Warnings = warnings
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not TranslationUnavailableException)
        {
            _logger?.LogError(ex, "Ошибка перевода Marian {Direction}", _paths.DirectionId);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private string TranslateSegment(string segment, string? prefix, List<string> warnings)
    {
        var cacheKey = prefix is null ? segment : $"{prefix} {segment}";

        if (_options.EnableCaching && _segmentCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var ids = new List<long>(segment.Length + 2);
        if (prefix is not null)
        {
            if (_tokenToId!.TryGetValue(prefix, out var prefixId))
            {
                ids.Add(prefixId);
            }
            else
            {
                warnings.Add($"Не найден языковой маркер {prefix}.");
            }
        }

        var tokens = _sourceTokenizer!.EncodeToTokens(segment, out _);
        foreach (var token in tokens)
        {
            if (_tokenToId!.TryGetValue(token.Value, out var id))
            {
                ids.Add(id);
            }
            else
            {
                ids.Add(_unknownTokenId);
            }
        }

        if (ids.Count == 0)
        {
            return string.Empty;
        }

        ids.Add(_config.EosTokenId);

        if (ids.Count > _config.MaxLength - 8)
        {
            warnings.Add("Слишком длинный фрагмент был сокращён.");
            ids.RemoveRange(_config.MaxLength - 8, ids.Count - (_config.MaxLength - 8));
            ids[^1] = _config.EosTokenId;
        }

        var hidden = RunEncoder(ids);
        var outputIds = RunDecoder(hidden, ids.Count);
        var translated = Decode(outputIds);
        if (_paths.TargetLanguage == Language.Russian)
        {
            translated = RussianPostProcessor.Normalize(translated);
        }

        if (_options.EnableCaching)
        {
            if (_segmentCache.Count > 1024)
            {
                _segmentCache.Clear();
            }

            _segmentCache.TryAdd(cacheKey, translated);
        }

        return translated;
    }

    private DenseTensor<float> RunEncoder(IReadOnlyList<long> ids)
    {
        var inputIds = new long[ids.Count];
        var attentionMask = new long[ids.Count];
        for (var i = 0; i < ids.Count; i++)
        {
            inputIds[i] = ids[i];
            attentionMask[i] = 1;
        }

        var inputs = new[]
        {
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(inputIds, new[] { 1, inputIds.Length })),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(attentionMask, new[] { 1, attentionMask.Length }))
        };

        using var results = _encoder!.Run(inputs);
        var tensor = results[0].AsTensor<float>();
        return new DenseTensor<float>(tensor.ToArray(), tensor.Dimensions.ToArray());
    }

    private List<int> RunDecoder(DenseTensor<float> encoderHidden, int encoderLength) =>
        _decoderUsesCache
            ? RunDecoderWithCache(encoderHidden, encoderLength)
            : RunDecoderFull(encoderHidden, encoderLength);

    private List<int> RunDecoderFull(DenseTensor<float> encoderHidden, int encoderLength)
    {
        var beamSize = Math.Clamp(_options.BeamSize, 1, 10);
        var eosId = _config.EosTokenId;
        var padId = _config.PadTokenId;
        var repetitionPenalty = (float)Math.Max(1.0, _options.RepetitionPenalty);
        var hiddenSize = encoderHidden.Dimensions[2];

        var hiddenData = encoderHidden.ToArray();
        var hiddenBlock = encoderLength * hiddenSize;
        var maxTokens = Math.Min(
            _options.MaxNewTokens,
            Math.Max(32, encoderLength * 3 + 16));

        var active = new List<BeamHypothesis>
        {
            new(
                new List<long> { _config.DecoderStartTokenId },
                new List<int>(),
                new HashSet<int>(),
                0.0)
        };
        var finished = new List<BeamHypothesis>();
        var topCount = beamSize + 1;
        Span<int> tokens = stackalloc int[topCount];
        Span<float> scores = stackalloc float[topCount];

        for (var step = 0; step < maxTokens && active.Count > 0; step++)
        {
            var batch = active.Count;
            var sequence = active[0].DecoderIds.Count;

            var inputIds = new long[batch * sequence];
            for (var b = 0; b < batch; b++)
            {
                for (var j = 0; j < sequence; j++)
                {
                    inputIds[b * sequence + j] = active[b].DecoderIds[j];
                }
            }

            var hiddenDataBatch = new float[batch * hiddenBlock];
            for (var b = 0; b < batch; b++)
            {
                Array.Copy(hiddenData, 0, hiddenDataBatch, b * hiddenBlock, hiddenBlock);
            }

            var encoderMask = new long[batch * encoderLength];
            Array.Fill(encoderMask, 1L);

            var inputs = new[]
            {
                NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(inputIds, new[] { batch, sequence })),
                NamedOnnxValue.CreateFromTensor("encoder_hidden_states", new DenseTensor<float>(hiddenDataBatch, new[] { batch, encoderLength, hiddenSize })),
                NamedOnnxValue.CreateFromTensor("encoder_attention_mask", new DenseTensor<long>(encoderMask, new[] { batch, encoderLength }))
            };

            using var results = _decoder!.Run(inputs);
            var tensor = results[0].AsTensor<float>();
            var dimensions = tensor.Dimensions;
            var outBatch = dimensions[0];
            var outSequence = dimensions[1];
            var vocabulary = dimensions[2];

            ReadOnlySpan<float> logits;
            float[]? fallback = null;
            if (tensor is DenseTensor<float> dense)
            {
                logits = dense.Buffer.Span;
            }
            else
            {
                fallback = tensor.ToArray();
                logits = fallback;
            }

            var candidates = new List<BeamCandidate>(batch * (beamSize + 1));

            for (var b = 0; b < outBatch; b++)
            {
                var hypothesis = active[b];
                var offset = (b * outSequence + (outSequence - 1)) * vocabulary;
                var beamLogits = logits.Slice(offset, vocabulary);

                var maxLogit = float.NegativeInfinity;
                for (var token = 0; token < vocabulary; token++)
                {
                    if (beamLogits[token] > maxLogit)
                    {
                        maxLogit = beamLogits[token];
                    }
                }

                double sumExp = 0;
                for (var token = 0; token < vocabulary; token++)
                {
                    sumExp += Math.Exp(beamLogits[token] - maxLogit);
                }

                var logZ = maxLogit + Math.Log(sumExp);

                var found = 0;

                for (var token = 0; token < vocabulary; token++)
                {
                    if (token == padId)
                    {
                        continue;
                    }

                    var score = beamLogits[token];
                    if (repetitionPenalty > 1f && hypothesis.TokenSet.Contains(token))
                    {
                        score = score > 0 ? score / repetitionPenalty : score * repetitionPenalty;
                    }

                    if (found < topCount)
                    {
                        var position = found;
                        while (position > 0 && scores[position - 1] < score)
                        {
                            scores[position] = scores[position - 1];
                            tokens[position] = tokens[position - 1];
                            position--;
                        }

                        scores[position] = score;
                        tokens[position] = token;
                        found++;
                    }
                    else if (score > scores[topCount - 1])
                    {
                        var position = topCount - 1;
                        while (position > 0 && scores[position - 1] < score)
                        {
                            scores[position] = scores[position - 1];
                            tokens[position] = tokens[position - 1];
                            position--;
                        }

                        scores[position] = score;
                        tokens[position] = token;
                    }
                }

                var hasEos = false;
                for (var index = 0; index < found; index++)
                {
                    if (tokens[index] == eosId)
                    {
                        hasEos = true;
                    }

                    candidates.Add(new BeamCandidate(b, tokens[index], hypothesis.Score + (scores[index] - logZ)));
                }

                if (!hasEos)
                {
                    var eosScore = beamLogits[eosId];
                    if (repetitionPenalty > 1f && hypothesis.TokenSet.Contains(eosId))
                    {
                        eosScore = eosScore > 0 ? eosScore / repetitionPenalty : eosScore * repetitionPenalty;
                    }

                    candidates.Add(new BeamCandidate(b, eosId, hypothesis.Score + (eosScore - logZ)));
                }
            }

            candidates.Sort((left, right) => right.Score.CompareTo(left.Score));

            var nextActive = new List<BeamHypothesis>(beamSize);
            var finishedThisStep = 0;
            foreach (var candidate in candidates)
            {
                var parent = active[candidate.Beam];
                if (candidate.Token == eosId)
                {
                    finished.Add(parent with { Score = candidate.Score });
                    finishedThisStep++;
                }
                else if (nextActive.Count < beamSize)
                {
                    var outputIds = new List<int>(parent.OutputIds) { candidate.Token };
                    var decoderIds = new List<long>(parent.DecoderIds) { candidate.Token };
                    var tokenSet = new HashSet<int>(parent.TokenSet) { candidate.Token };
                    nextActive.Add(new BeamHypothesis(decoderIds, outputIds, tokenSet, candidate.Score));
                }

                if (nextActive.Count + finishedThisStep >= beamSize)
                {
                    break;
                }
            }

            active = nextActive;

            if (finished.Count >= beamSize)
            {
                break;
            }
        }

        var pool = new List<BeamHypothesis>(finished.Count + active.Count);
        pool.AddRange(finished);
        pool.AddRange(active);
        if (pool.Count == 0)
        {
            return new List<int>();
        }

        var lengthPenalty = Math.Max(0.0, _options.LengthPenalty);
        var best = pool[0];
        var bestScore = NormalizeScore(best, lengthPenalty);
        for (var index = 1; index < pool.Count; index++)
        {
            var score = NormalizeScore(pool[index], lengthPenalty);
            if (score > bestScore)
            {
                best = pool[index];
                bestScore = score;
            }
        }

        return best.OutputIds;
    }

    private List<int> RunDecoderWithCache(DenseTensor<float> encoderHidden, int encoderLength)
    {
        var beamSize = Math.Clamp(_options.BeamSize, 1, 10);
        var eosId = _config.EosTokenId;
        var padId = _config.PadTokenId;
        var repetitionPenalty = (float)Math.Max(1.0, _options.RepetitionPenalty);
        var hiddenSize = encoderHidden.Dimensions[2];
        var topCount = beamSize + 1;

        var encoderTensor = new DenseTensor<float>(encoderHidden.ToArray(), new[] { 1, encoderLength, hiddenSize });
        DenseTensor<float>[]? encoderCache = null;

        var maxTokens = Math.Min(
            _options.MaxNewTokens,
            Math.Max(32, encoderLength * 3 + 16));

        var active = new List<CacheHypothesis>
        {
            new(null, new List<int>(), new HashSet<int>(), 0.0, _config.DecoderStartTokenId, true)
        };
        var finished = new List<CacheHypothesis>();

        for (var step = 0; step < maxTokens && active.Count > 0; step++)
        {
            var batch = active.Count;
            var isFirst = active[0].IsFirst;
            var presentForParent = new DenseTensor<float>[batch][];
            for (var b = 0; b < batch; b++)
            {
                presentForParent[b] = new DenseTensor<float>[_presentOutputNames.Length];
            }

            var candidates = new List<CacheCandidate>(batch * topCount);

            var inputIds = new long[batch];
            for (var b = 0; b < batch; b++)
            {
                inputIds[b] = active[b].NextToken;
            }

            var batchEncoder = RepeatFirstDimension(encoderTensor, batch);
            var batchMaskData = new long[batch * encoderLength];
            Array.Fill(batchMaskData, 1L);

            var inputs = new List<NamedOnnxValue>(_pastInputNames.Length + 4)
            {
                NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(inputIds, new[] { batch, 1 })),
                NamedOnnxValue.CreateFromTensor("encoder_hidden_states", batchEncoder),
                NamedOnnxValue.CreateFromTensor("encoder_attention_mask",
                    new DenseTensor<long>(batchMaskData, new[] { batch, encoderLength }))
            };

            for (var index = 0; index < _pastInputNames.Length; index++)
            {
                var isEncoder = _presentOutputNames[index].Contains(".encoder.", StringComparison.Ordinal);
                DenseTensor<float> past;
                if (isFirst)
                {
                    past = new DenseTensor<float>(Array.Empty<float>(), new[] { batch, 8, 0, 64 });
                }
                else if (isEncoder)
                {
                    past = RepeatFirstDimension(active[0].Past![index], batch);
                }
                else
                {
                    past = ConcatFirstDimension(active.Select(hypothesis => hypothesis.Past![index]).ToArray());
                }

                inputs.Add(NamedOnnxValue.CreateFromTensor(_pastInputNames[index], past));
            }

            inputs.Add(NamedOnnxValue.CreateFromTensor("use_cache_branch",
                new DenseTensor<bool>(new[] { !isFirst }, new[] { 1 })));

            using var results = _decoder!.Run(inputs);
            var tensor = results[0].AsTensor<float>();
            var vocabulary = tensor.Dimensions[2];

            ReadOnlySpan<float> logits;
            float[]? fallback = null;
            if (tensor is DenseTensor<float> dense)
            {
                logits = dense.Buffer.Span;
            }
            else
            {
                fallback = tensor.ToArray();
                logits = fallback;
            }

            for (var b = 0; b < batch; b++)
            {
                var hypothesis = active[b];
                var beamLogits = logits.Slice(b * vocabulary, vocabulary);

                var maxLogit = float.NegativeInfinity;
                for (var token = 0; token < vocabulary; token++)
                {
                    if (beamLogits[token] > maxLogit)
                    {
                        maxLogit = beamLogits[token];
                    }
                }

                double sumExp = 0;
                for (var token = 0; token < vocabulary; token++)
                {
                    sumExp += Math.Exp(beamLogits[token] - maxLogit);
                }

                var logZ = maxLogit + Math.Log(sumExp);
                var tokens = new int[topCount];
                var scores = new float[topCount];
                var found = 0;

                for (var token = 0; token < vocabulary; token++)
                {
                    if (token == padId)
                    {
                        continue;
                    }

                    var score = beamLogits[token];
                    if (repetitionPenalty > 1f && hypothesis.TokenSet.Contains(token))
                    {
                        score = score > 0 ? score / repetitionPenalty : score * repetitionPenalty;
                    }

                    if (found < topCount)
                    {
                        var position = found;
                        while (position > 0 && scores[position - 1] < score)
                        {
                            scores[position] = scores[position - 1];
                            tokens[position] = tokens[position - 1];
                            position--;
                        }

                        scores[position] = score;
                        tokens[position] = token;
                        found++;
                    }
                    else if (score > scores[topCount - 1])
                    {
                        var position = topCount - 1;
                        while (position > 0 && scores[position - 1] < score)
                        {
                            scores[position] = scores[position - 1];
                            tokens[position] = tokens[position - 1];
                            position--;
                        }

                        scores[position] = score;
                        tokens[position] = token;
                    }
                }

                var hasEos = false;
                for (var index = 0; index < found; index++)
                {
                    if (tokens[index] == eosId)
                    {
                        hasEos = true;
                    }

                    candidates.Add(new CacheCandidate(b, tokens[index], hypothesis.Score + (scores[index] - logZ)));
                }

                if (!hasEos)
                {
                    var eosScore = beamLogits[eosId];
                    if (repetitionPenalty > 1f && hypothesis.TokenSet.Contains(eosId))
                    {
                        eosScore = eosScore > 0 ? eosScore / repetitionPenalty : eosScore * repetitionPenalty;
                    }

                    candidates.Add(new CacheCandidate(b, eosId, hypothesis.Score + (eosScore - logZ)));
                }
            }

            encoderCache ??= new DenseTensor<float>[_presentOutputNames.Length];
            for (var index = 0; index < _presentOutputNames.Length; index++)
            {
                var isEncoder = _presentOutputNames[index].Contains(".encoder.", StringComparison.Ordinal);
                if (isEncoder && encoderCache[index] is not null)
                {
                    var cached = encoderCache[index]!;
                    for (var b = 0; b < batch; b++)
                    {
                        presentForParent[b][index] = cached;
                    }

                    continue;
                }

                var source = results.First(result => result.Name == _presentOutputNames[index]).AsTensor<float>();
                if (isEncoder)
                {
                    var sliced = SliceFirstDimension(source, 0, batch);
                    encoderCache[index] = sliced;
                    for (var b = 0; b < batch; b++)
                    {
                        presentForParent[b][index] = sliced;
                    }
                }
                else
                {
                    for (var b = 0; b < batch; b++)
                    {
                        presentForParent[b][index] = SliceFirstDimension(source, b, batch);
                    }
                }
            }

            candidates.Sort((left, right) => right.Score.CompareTo(left.Score));

            var nextActive = new List<CacheHypothesis>(beamSize);
            var finishedThisStep = 0;
            foreach (var candidate in candidates)
            {
                var parent = active[candidate.Beam];
                if (candidate.Token == eosId)
                {
                    finished.Add(parent with { Score = candidate.Score });
                    finishedThisStep++;
                }
                else if (nextActive.Count < beamSize)
                {
                    var outputIds = new List<int>(parent.OutputIds) { candidate.Token };
                    var tokenSet = new HashSet<int>(parent.TokenSet) { candidate.Token };
                    nextActive.Add(new CacheHypothesis(
                        presentForParent[candidate.Beam],
                        outputIds,
                        tokenSet,
                        candidate.Score,
                        candidate.Token,
                        false));
                }

                if (nextActive.Count + finishedThisStep >= beamSize)
                {
                    break;
                }
            }

            active = nextActive;

            if (finished.Count >= beamSize)
            {
                break;
            }
        }

        var pool = new List<CacheHypothesis>(finished.Count + active.Count);
        pool.AddRange(finished);
        pool.AddRange(active);
        if (pool.Count == 0)
        {
            return new List<int>();
        }

        var lengthPenalty = Math.Max(0.0, _options.LengthPenalty);
        var best = pool[0];
        var bestScore = NormalizeScore(best, lengthPenalty);
        for (var index = 1; index < pool.Count; index++)
        {
            var score = NormalizeScore(pool[index], lengthPenalty);
            if (score > bestScore)
            {
                best = pool[index];
                bestScore = score;
            }
        }

        return best.OutputIds;
    }

    private static DenseTensor<float> RepeatFirstDimension(Tensor<float> source, int count)
    {
        var data = source.ToArray();
        var block = data.Length;
        var repeated = new float[block * count];
        for (var index = 0; index < count; index++)
        {
            Array.Copy(data, 0, repeated, index * block, block);
        }

        var dimensions = source.Dimensions.ToArray();
        dimensions[0] = count;
        return new DenseTensor<float>(repeated, dimensions);
    }

    private static DenseTensor<float> SliceFirstDimension(Tensor<float> source, int index, int batchSize)
    {
        var data = source.ToArray();
        var dimensions = source.Dimensions.ToArray();
        var block = data.Length / batchSize;
        var sliced = new float[block];
        Array.Copy(data, index * block, sliced, 0, block);
        dimensions[0] = 1;
        return new DenseTensor<float>(sliced, dimensions);
    }

    private static DenseTensor<float> ConcatFirstDimension(IReadOnlyList<DenseTensor<float>> sources)
    {
        var first = sources[0];
        var block = first.ToArray().Length;
        var combined = new float[block * sources.Count];
        for (var index = 0; index < sources.Count; index++)
        {
            Array.Copy(sources[index].ToArray(), 0, combined, index * block, block);
        }

        var dimensions = first.Dimensions.ToArray();
        dimensions[0] = sources.Count;
        return new DenseTensor<float>(combined, dimensions);
    }

    private static double NormalizeScore(BeamHypothesis hypothesis, double lengthPenalty)
    {
        var length = Math.Max(1, hypothesis.OutputIds.Count);
        return hypothesis.Score / Math.Pow(length, lengthPenalty);
    }

    private static double NormalizeScore(CacheHypothesis hypothesis, double lengthPenalty)
    {
        var length = Math.Max(1, hypothesis.OutputIds.Count);
        return hypothesis.Score / Math.Pow(length, lengthPenalty);
    }

    private sealed record CacheHypothesis(
        DenseTensor<float>[]? Past,
        List<int> OutputIds,
        HashSet<int> TokenSet,
        double Score,
        long NextToken,
        bool IsFirst);

    private readonly record struct CacheCandidate(int Beam, int Token, double Score);

    private sealed record BeamHypothesis(
        List<long> DecoderIds,
        List<int> OutputIds,
        HashSet<int> TokenSet,
        double Score);

    private readonly record struct BeamCandidate(int Beam, int Token, double Score);

    private string Decode(IReadOnlyList<int> ids)
    {
        var plain = new StringBuilder();
        var targetIds = new List<int>();

        void FlushTargetIds()
        {
            if (targetIds.Count == 0)
            {
                return;
            }

            plain.Append(_targetTokenizer!.Decode(targetIds));
            targetIds.Clear();
        }

        foreach (var id in ids)
        {
            if (!_idToToken!.TryGetValue(id, out var piece))
            {
                continue;
            }

            if (piece is "</s>" or "<pad>" or "<unk>")
            {
                continue;
            }

            if (_targetTokenizer!.Vocabulary.TryGetValue(piece, out var targetId))
            {
                targetIds.Add(targetId);
            }
            else
            {
                FlushTargetIds();
                plain.Append(piece.Replace('\u2581', ' '));
            }
        }

        FlushTargetIds();
        return plain.ToString().Trim();
    }

    private void ValidateRequest(TranslationRequest request)
    {
        switch (_paths.Kind)
        {
            case MarianModelKind.Direct:
                if (request.SourceLanguage != _paths.SourceLanguage ||
                    request.TargetLanguage != _paths.TargetLanguage)
                {
                    throw new InvalidOperationException(
                        $"Движок {Id} переводит только {_paths.DirectionId}.");
                }

                break;
            case MarianModelKind.MultiToEnglish:
                if (request.TargetLanguage != Language.English)
                {
                    throw new InvalidOperationException(
                        $"Движок {Id} переводит только на английский.");
                }

                break;
            case MarianModelKind.EnglishToMulti:
                if (request.SourceLanguage != Language.English)
                {
                    throw new InvalidOperationException(
                        $"Движок {Id} переводит только с английского.");
                }

                break;
        }
    }

    private void EnsureInitialized()
    {
        if (_encoder is not null && _decoder is not null)
        {
            return;
        }

        lock (_initLock)
        {
            if (_encoder is not null && _decoder is not null)
            {
                return;
            }

            if (_initializationFailed)
            {
                throw new TranslationUnavailableException(
                    $"Модель {_paths.DirectionId} не удалось загрузить.");
            }

            try
            {
                var sessionOptions = new SessionOptions
                {
                    GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                    IntraOpNumThreads = _options.IntraOpThreads,
                    InterOpNumThreads = 1
                };

                _encoder = new InferenceSession(_paths.EncoderPath, sessionOptions);
                _decoder = new InferenceSession(_paths.DecoderPath, sessionOptions);

                _decoderUsesCache = _decoder.InputMetadata.ContainsKey("use_cache_branch");
                if (_decoderUsesCache)
                {
                    _pastInputNames = _decoder.InputMetadata.Keys
                        .Where(name => name.StartsWith("past_key_values.", StringComparison.Ordinal))
                        .ToArray();
                    _presentOutputNames = _pastInputNames
                        .Select(name => "present" + name["past_key_values".Length..])
                        .ToArray();
                }

                _sourceTokenizer = SentencePieceTokenizer.Create(
                    File.OpenRead(_paths.SourceSpmPath), addBeginningOfSentence: false, addEndOfSentence: false);
                _targetTokenizer = SentencePieceTokenizer.Create(
                    File.OpenRead(_paths.TargetSpmPath), addBeginningOfSentence: false, addEndOfSentence: false);

                _tokenToId = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(_paths.VocabPath))
                             ?? throw new InvalidOperationException("Не удалось прочитать vocab.json.");

                _idToToken = new Dictionary<int, string>(_tokenToId.Count);
                foreach (var pair in _tokenToId)
                {
                    _idToToken[pair.Value] = pair.Key;
                }

                _unknownTokenId = _tokenToId.TryGetValue("<unk>", out var unk) ? unk : 1;
                _logger?.LogInformation("Модель {Direction} загружена", _paths.DirectionId);
            }
            catch (Exception ex)
            {
                _initializationFailed = true;
                InitializationError = ex.Message;
                _logger?.LogError(ex, "Не удалось инициализировать модель {Direction}", _paths.DirectionId);
                throw new TranslationUnavailableException(
                    $"Не удалось загрузить модель {_paths.DirectionId}: {ex.Message}");
            }
        }
    }

    private static string NormalizeLine(string line)
    {
        var builder = new StringBuilder(line.Length);
        var previousSpace = false;
        foreach (var ch in line)
        {
            var isSpace = ch is ' ' or '\t';
            if (isSpace)
            {
                if (!previousSpace)
                {
                    builder.Append(' ');
                }

                previousSpace = true;
            }
            else
            {
                builder.Append(ch);
                previousSpace = false;
            }
        }

        return builder.ToString().Trim();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _encoder?.Dispose();
        _decoder?.Dispose();
        _gate.Dispose();
        _segmentCache.Clear();
    }
}
