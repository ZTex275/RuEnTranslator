using System.Text.RegularExpressions;

namespace RuEnTranslator.Core.Services;

/// <summary>
/// Fixes a small set of recurring spelling errors produced by the compact
/// Russian translation model.
/// </summary>
public static class RussianPostProcessor
{
    private static readonly (Regex Pattern, string Replacement)[] Rules = BuildRules();

    public static string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var result = text;
        foreach (var (pattern, replacement) in Rules)
        {
            result = pattern.Replace(result, match => ApplyCase(match.Value, replacement));
        }

        return result;
    }

    private static (Regex, string)[] BuildRules() => new (Regex, string)[]
    {
        (new Regex(@"\bсбойов\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled), "сбоев"),
        (new Regex(@"\bрасчит", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled), "рассчит"),
        (new Regex(@"\bприйд", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled), "прид"),
        (new Regex(@"\bвообщем\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled), "в общем")
    };

    private static string ApplyCase(string original, string replacement)
    {
        if (replacement.Length == 0 || original.Length == 0)
        {
            return replacement;
        }

        if (!char.IsUpper(original[0]) || !char.IsLower(replacement[0]))
        {
            return replacement;
        }

        return char.ToUpperInvariant(replacement[0]) + replacement[1..];
    }
}
