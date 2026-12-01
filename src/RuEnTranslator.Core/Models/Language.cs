namespace RuEnTranslator.Core.Models;

public enum Language
{
    Russian,
    English
}

public static class LanguageExtensions
{
    public static string ToCode(this Language language) => language switch
    {
        Language.Russian => "ru",
        Language.English => "en",
        _ => throw new ArgumentOutOfRangeException(nameof(language))
    };

    public static string ToDisplayName(this Language language) => language switch
    {
        Language.Russian => "Русский",
        Language.English => "English",
        _ => throw new ArgumentOutOfRangeException(nameof(language))
    };

    public static Language Other(this Language language) =>
        language == Language.Russian ? Language.English : Language.Russian;

    public static bool TryFromCode(string? code, out Language language)
    {
        switch (code?.Trim().ToLowerInvariant())
        {
            case "ru":
            case "rus":
                language = Language.Russian;
                return true;
            case "en":
            case "eng":
                language = Language.English;
                return true;
            default:
                language = default;
                return false;
        }
    }
}
