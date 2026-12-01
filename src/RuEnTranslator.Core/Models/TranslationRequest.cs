namespace RuEnTranslator.Core.Models;

public sealed record TranslationRequest
{
    public required string Text { get; init; }

    public Language SourceLanguage { get; init; }

    public Language TargetLanguage { get; init; }

    public bool SourceLanguageIsAuto { get; init; }

    public static TranslationRequest Create(string text, Language source, Language target, bool auto = false) =>
        new()
        {
            Text = text ?? string.Empty,
            SourceLanguage = source,
            TargetLanguage = target,
            SourceLanguageIsAuto = auto
        };
}

public sealed record TranslationResult
{
    public required string SourceText { get; init; }

    public required string TranslatedText { get; init; }

    public required Language SourceLanguage { get; init; }

    public required Language TargetLanguage { get; init; }

    public required string EngineName { get; init; }

    public long ElapsedMilliseconds { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public bool IsEmpty => string.IsNullOrWhiteSpace(TranslatedText);
}
