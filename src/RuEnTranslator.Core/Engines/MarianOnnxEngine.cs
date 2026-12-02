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

            var lines = TextSegmenter.SplitIntoLines(text);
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

    private List<int> RunDecoder(DenseTensor<float> encoderHidden, int encoderLength)
    {
        var decoderIds = new List<long> { _config.DecoderStartTokenId };
        var outputIds = new List<int>();
        var encoderMask = new long[encoderLength];
        Array.Fill(encoderMask, 1L);

        var maxTokens = Math.Min(
            _options.MaxNewTokens,
            Math.Max(32, encoderLength * 3 + 16));

        for (var step = 0; step < maxTokens; step++)
        {
            var currentIds = decoderIds.ToArray();
            var inputs = new[]
            {
                NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(currentIds, new[] { 1, currentIds.Length })),
                NamedOnnxValue.CreateFromTensor("encoder_hidden_states", encoderHidden),
                NamedOnnxValue.CreateFromTensor("encoder_attention_mask", new DenseTensor<long>(encoderMask, new[] { 1, encoderMask.Length }))
            };

            using var results = _decoder!.Run(inputs);
            var logits = results[0].AsTensor<float>();
            var sequence = logits.Dimensions[1];
            var vocabulary = logits.Dimensions[2];

            var bestId = 0;
            var bestScore = float.NegativeInfinity;
            for (var token = 0; token < vocabulary; token++)
            {
                if (token == _config.PadTokenId)
                {
                    continue;
                }

                var score = logits[0, sequence - 1, token];
                if (score > bestScore)
                {
                    bestScore = score;
                    bestId = token;
                }
            }

            if (bestId == _config.EosTokenId)
            {
                break;
            }

            outputIds.Add(bestId);
            decoderIds.Add(bestId);
        }

        return outputIds;
    }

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
