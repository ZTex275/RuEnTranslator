namespace RuEnTranslator.Core.Services;

public static class LanguageDetector
{
    public static Models.Language Detect(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Models.Language.Russian;
        }

        var cyrillic = 0;
        var latin = 0;
        foreach (var ch in text)
        {
            if (ch is >= '\u0400' and <= '\u04FF')
            {
                cyrillic++;
            }
            else if (ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
            {
                latin++;
            }
        }

        return cyrillic >= latin ? Models.Language.Russian : Models.Language.English;
    }
}
