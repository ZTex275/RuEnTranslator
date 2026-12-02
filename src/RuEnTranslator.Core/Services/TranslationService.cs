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
            .Select(model => new EngineStatus(model.DirectionId, "Нейросеть Marian (офлайн)", model.IsComplete))
            .ToList();

    public bool IsReady(Language source, Language target)
    {
        var route = TranslationRoutePlanner.Build(_repository, source, target);
        if (route is null)
        {
            return false;
        }

        return route.All(step => GetOrCreateEngine(step.Model).IsAvailable);
    }

    public bool CanTranslate(Language source, Language target) =>
        TranslationRoutePlanner.HasRoute(_repository, source, target);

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

        var cacheKey = $"{source.ToCode()}|{target.ToCode()}|{text}";
        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var route = TranslationRoutePlanner.Build(_repository, source, target);
        if (route is null || route.Count == 0)
        {
            throw new TranslationUnavailableException(
                $"Офлайн-модель {source.ToCode()}→{target.ToCode()} не найдена. " +
                "Проверьте папку models и повторите попытку.");
        }

        var engines = new List<(TranslationStep Step, ITranslationEngine Engine)>(route.Count);
        foreach (var step in route)
        {
            var engine = GetOrCreateEngine(step.Model);
            if (!engine.IsAvailable)
            {
                var detail = (engine as MarianOnnxEngine)?.InitializationError;
                throw new TranslationUnavailableException(
                    detail is null
                        ? $"Модель {step.Model.DirectionId} ещё не готова. Попробуйте через несколько секунд."
                        : $"Модель {step.Model.DirectionId} не загрузилась: {detail}");
            }

            engines.Add((step, engine));
        }

        var stopwatch = Stopwatch.StartNew();
        var currentText = text;
        var warnings = new List<string>();

        foreach (var (step, engine) in engines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stepRequest = TranslationRequest.Create(
                currentText,
                step.SourceLanguage,
                step.TargetLanguage);
            var stepResult = await engine.TranslateAsync(stepRequest, cancellationToken).ConfigureAwait(false);
            currentText = stepResult.TranslatedText;
            warnings.AddRange(stepResult.Warnings);
        }

        stopwatch.Stop();

        var result = new TranslationResult
        {
            SourceText = text,
            TranslatedText = currentText,
            SourceLanguage = source,
            TargetLanguage = target,
            EngineName = engines.Count > 1
                ? "Нейросеть Marian (офлайн, через английский)"
                : "Нейросеть Marian (офлайн)",
            ElapsedMilliseconds = stopwatch.ElapsedMilliseconds,
            Warnings = warnings
        };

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
