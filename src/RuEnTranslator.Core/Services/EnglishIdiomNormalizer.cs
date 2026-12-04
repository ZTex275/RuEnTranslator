using System.Text.RegularExpressions;

namespace RuEnTranslator.Core.Services;

/// <summary>
/// Prepares English text for a compact neural model by replacing idioms and slang
/// with plain wording that the model reliably translates.
/// </summary>
public static class EnglishIdiomNormalizer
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

    private static (Regex, string)[] BuildRules()
    {
        var pairs = new (string Phrase, string Replacement)[]
        {
            ("betting that", "counting on the fact that"),
            ("at the end of the day", "ultimately"),
            ("think outside the box", "think creatively"),
            ("hit the ground running", "start quickly and effectively"),
            ("best of both worlds", "the advantages of both options"),
            ("once in a blue moon", "very rarely"),
            ("as a rule of thumb", "as a general rule"),
            ("get the ball rolling", "get started"),
            ("go the extra mile", "make extra effort"),
            ("break the ice", "start a conversation"),
            ("spill the beans", "reveal the secret"),
            ("ahead of the curve", "more advanced than others"),
            ("on the same page", "in agreement"),
            ("in the long run", "in the long term"),
            ("take into account", "consider"),
            ("look forward to", "await"),
            ("keep an eye on", "monitor"),
            ("make up for", "compensate for"),
            ("put up with", "tolerate"),
            ("hold off on", "delay"),
            ("holding off on", "delaying"),
            ("holds off on", "delays"),
            ("held off on", "delayed"),
            ("capitalize on", "take advantage of"),
            ("capitalizes on", "takes advantage of"),
            ("capitalized on", "took advantage of"),
            ("capitalizing on", "taking advantage of"),
            ("cash in on", "take advantage of"),
            ("cashes in on", "takes advantage of"),
            ("cashed in on", "took advantage of"),
            ("cashing in on", "taking advantage of"),
            ("seasonal buzz", "seasonal boom"),
            ("persistent glitches", "recurring bugs"),
            ("persistent bugs", "recurring bugs"),
            ("iron out", "fix"),
            ("irons out", "fixes"),
            ("ironed out", "fixed"),
            ("ironing out", "fixing"),
            ("hold off", "delay"),
            ("backfire", "have the opposite effect"),
            ("backfires", "has the opposite effect"),
            ("backfired", "had the opposite effect"),
            ("backfiring", "having the opposite effect"),
            ("bet on", "count on"),
            ("bets on", "counts on"),
            ("bet that", "counted on the fact that"),
            ("bets that", "counts on the fact that"),
            ("seamless", "flawless"),
            ("glitches", "bugs"),
            ("glitch", "bug"),
            ("run out of", "exhaust"),
            ("get rid of", "remove"),
            ("come up with", "propose"),
            ("figure out", "determine"),
            ("find out", "discover"),
            ("point out", "note"),
            ("carry out", "perform"),
            ("bring about", "cause"),
            ("account for", "explain"),
            ("take over", "assume control of"),
            ("look after", "care for"),
            ("look into", "investigate"),
            ("deal with", "handle"),
            ("call off", "cancel"),
            ("put off", "postpone"),
            ("turn down", "reject"),
            ("run into", "encounter"),
            ("cut corners", "do things carelessly")
        };

        return pairs
            .OrderByDescending(pair => pair.Phrase.Length)
            .Select(pair => (
                new Regex(
                    $@"\b{Regex.Escape(pair.Phrase)}\b",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled),
                pair.Replacement))
            .ToArray();
    }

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
