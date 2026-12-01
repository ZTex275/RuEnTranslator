using Microsoft.Extensions.Logging.Abstractions;
using RuEnTranslator.Core.Engines;
using RuEnTranslator.Core.Models;
using RuEnTranslator.Core.Services;
using Xunit;

namespace RuEnTranslator.Tests;

public sealed class MarianTranslationTests : IClassFixture<MarianFixture>
{
    private readonly MarianFixture _fixture;

    public MarianTranslationTests(MarianFixture fixture)
    {
        _fixture = fixture;
    }

    [SkippableFact]
    public async Task RussianToEnglish_TranslatesCommonPhrase()
    {
        Skip.If(!_fixture.HasModels, "Модели не найдены. Запустите scripts/fetch-models.sh");

        var result = await _fixture.Service.TranslateAsync(
            TranslationRequest.Create("Привет, мир!", Language.Russian, Language.English));

        Assert.Contains("Hello", result.TranslatedText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("world", result.TranslatedText, StringComparison.OrdinalIgnoreCase);
    }

    [SkippableFact]
    public async Task EnglishToRussian_TranslatesCommonPhrase()
    {
        Skip.If(!_fixture.HasModels, "Модели не найдены. Запустите scripts/fetch-models.sh");

        var result = await _fixture.Service.TranslateAsync(
            TranslationRequest.Create("How are you?", Language.English, Language.Russian));

        Assert.Contains("Как", result.TranslatedText);
    }

    [SkippableFact]
    public async Task AutoDetectsSourceLanguage()
    {
        Skip.If(!_fixture.HasModels, "Модели не найдены. Запустите scripts/fetch-models.sh");

        var result = await _fixture.Service.TranslateAsync(
            TranslationRequest.Create("I like reading books in the evening.", Language.Russian, Language.Russian, auto: true)
                with { TargetLanguage = Language.Russian });

        Assert.Equal(Language.English, result.SourceLanguage);
        Assert.Equal(Language.Russian, result.TargetLanguage);
        Assert.False(string.IsNullOrWhiteSpace(result.TranslatedText));
    }

    [SkippableFact]
    public async Task EmptyTextReturnsEmpty()
    {
        var result = await _fixture.Service.TranslateAsync(
            TranslationRequest.Create("   ", Language.Russian, Language.English));

        Assert.True(result.IsEmpty);
    }
}

public sealed class MarianFixture : IDisposable
{
    public MarianFixture()
    {
        var directory = FindModelsDirectory();
        HasModels = directory is not null;
        var repository = new ModelRepository(directory ?? Path.Combine(Path.GetTempPath(), "ruen-missing-models"));
        Service = new TranslationService(
            repository,
            new MarianOnnxEngineOptions { IntraOpThreads = 2 },
            NullLoggerFactory.Instance);
    }

    public bool HasModels { get; }

    public TranslationService Service { get; }

    public void Dispose()
    {
    }

    private static string? FindModelsDirectory()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("RUEN_MODELS_DIR");
        if (!string.IsNullOrWhiteSpace(fromEnvironment) && Directory.Exists(fromEnvironment))
        {
            return fromEnvironment;
        }

        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "models");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }
}
