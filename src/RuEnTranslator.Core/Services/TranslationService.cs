using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using RuEnTranslator.Core.Engines;
using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Services;

public sealed class TranslationService
{
    private readonly ModelRepository _repository;
    private readonly MarianOnnxEngineOptions _engineOptions;
    private readonly ILoggerFactory? _loggerFactory;
    private readonly ILogger<TranslationService>? _logger;
    private readonly ConcurrentDictionary<string, ITranslationEngine> _engines = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, TranslationResult> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _cacheOrder = new();
    private readonly int _cacheCapacity;

    public TranslationService(
        ModelRepository repository,
        MarianOnnxEngineOptions engineOptions,
        ILoggerFactory? loggerFactory = null,
        int cacheCapacity = 256)
    {
        _repository = repository;
        _engineOptions = engineOptions;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory?.CreateLogger<TranslationService>();
        _cacheCapacity = Math.Max(16, cacheCapacity);
    }

    public ModelRepository Repository => _repository;

    public IReadOnlyList<EngineStatus> GetStatus() =>
        _repository.Models
            .Select(model =>
            {
                var engine = GetOrCreateEngine(model);
                return new EngineStatus(model.DirectionId, engine.DisplayName, engine.IsAvailable);
            })
            .ToList();

    public bool IsReady(Language source, Language target)
    {
        var model = _repository.Find(source, target);
        return model is not null && GetOrCreateEngine(model).IsAvailable;
    }

    public async Task<TranslationResult> TranslateAsync(
        TranslationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var text = request.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return new TranslationResult
            {
                SourceText = text,
                TranslatedText = string.Empty,
                SourceLanguage = request.SourceLanguage,
                TargetLanguage = request.TargetLanguage,
                EngineName = "—"
            };
        }

        var source = request.SourceLanguageIsAuto
            ? LanguageDetector.Detect(text)
            : request.SourceLanguage;
        var target = request.TargetLanguage;

        if (source == target)
        {
            return new TranslationResult
            {
                SourceText = text,
                TranslatedText = text,
                SourceLanguage = source,
                TargetLanguage = target,
                EngineName = "Оригинал"
            };
        }

        var adjusted = request with { SourceLanguage = source, TargetLanguage = target };
        var cacheKey = $"{source.ToCode()}|{target.ToCode()}|{text}";
        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var model = _repository.Find(source, target);
        if (model is null)
        {
            throw new TranslationUnavailableException(
                $"Офлайн-модель {source.ToCode()}→{target.ToCode()} не найдена. " +
                "Проверьте папку models и повторите попытку.");
        }

        var engine = GetOrCreateEngine(model);
        if (!engine.IsAvailable)
        {
            var detail = (engine as MarianOnnxEngine)?.InitializationError;
            throw new TranslationUnavailableException(
                detail is null
                    ? $"Модель {model.DirectionId} ещё не готова. Попробуйте через несколько секунд."
                    : $"Модель {model.DirectionId} не загрузилась: {detail}");
        }

        var stopwatch = Stopwatch.StartNew();
        var result = await engine.TranslateAsync(adjusted, cancellationToken).ConfigureAwait(false);
        stopwatch.Stop();

        if (result.ElapsedMilliseconds == 0)
        {
            result = result with { ElapsedMilliseconds = stopwatch.ElapsedMilliseconds };
        }

        StoreInCache(cacheKey, result);
        _logger?.LogDebug("Перевод {Source}->{Target}: {Length} символов за {Elapsed} мс",
            source, target, text.Length, result.ElapsedMilliseconds);
        return result;
    }

    public void ClearCache()
    {
        _cache.Clear();
        while (_cacheOrder.TryDequeue(out _))
        {
        }
    }

    private ITranslationEngine GetOrCreateEngine(MarianModelPaths model) =>
        _engines.GetOrAdd(model.Directory, _ => new MarianOnnxEngine(
            model,
            _engineOptions,
            _loggerFactory?.CreateLogger<MarianOnnxEngine>()));

    private void StoreInCache(string key, TranslationResult result)
    {
        _cache[key] = result;
        _cacheOrder.Enqueue(key);
        while (_cacheOrder.Count > _cacheCapacity && _cacheOrder.TryDequeue(out var oldest))
        {
            _cache.TryRemove(oldest, out _);
        }
    }
}

public sealed record EngineStatus(string DirectionId, string DisplayName, bool IsAvailable);
