namespace RuEnTranslator.Core.Models;

public enum Language
{
    English,
    Russian,
    German,
    French,
    Spanish,
    Italian,
    Portuguese,
    Dutch,
    Polish,
    Czech,
    Swedish,
    Danish,
    Norwegian,
    Finnish,
    Hungarian,
    Romanian,
    Bulgarian,
    Greek,
    Ukrainian,
    Turkish,
    Croatian,
    Serbian,
    Estonian,
    Latvian,
    Lithuanian,
    Catalan,
    Icelandic,
    Belarusian,
    Albanian,
    Slovenian,
    Irish,
    Welsh,
    Chinese,
    Japanese,
    Arabic,
    Hindi,
    Bengali,
    Vietnamese,
    Thai,
    Indonesian,
    Malay,
    Persian,
    Hebrew,
    Urdu,
    Tamil,
    Telugu,
    Malayalam,
    Kannada,
    Gujarati,
    Marathi,
    Punjabi,
    Sinhala,
    Khmer,
    Lao,
    Burmese,
    Georgian,
    Armenian,
    Kazakh,
    Uzbek,
    Azerbaijani,
    Mongolian
}

public sealed record LanguageInfo(
    Language Language,
    string Code,
    string OpusToken,
    string DisplayName,
    string TtsLocale,
    string[] Aliases);

public static class LanguageCatalog
{
    private static readonly LanguageInfo[] Items =
    {
        new(Language.English, "en", "eng", "Английский", "en-US", new[] { "eng" }),
        new(Language.Russian, "ru", "rus", "Русский", "ru-RU", new[] { "rus" }),
        new(Language.German, "de", "deu", "Немецкий", "de-DE", new[] { "deu", "ger" }),
        new(Language.French, "fr", "fra", "Французский", "fr-FR", new[] { "fra", "fre" }),
        new(Language.Spanish, "es", "spa", "Испанский", "es-ES", new[] { "spa" }),
        new(Language.Italian, "it", "ita", "Итальянский", "it-IT", new[] { "ita" }),
        new(Language.Portuguese, "pt", "por", "Португальский", "pt-PT", new[] { "por" }),
        new(Language.Dutch, "nl", "nld", "Нидерландский", "nl-NL", new[] { "nld", "dut" }),
        new(Language.Polish, "pl", "pol", "Польский", "pl-PL", new[] { "pol" }),
        new(Language.Czech, "cs", "ces", "Чешский", "cs-CZ", new[] { "ces", "cze" }),
        new(Language.Swedish, "sv", "swe", "Шведский", "sv-SE", new[] { "swe" }),
        new(Language.Danish, "da", "dan", "Датский", "da-DK", new[] { "dan" }),
        new(Language.Norwegian, "no", "nob", "Норвежский", "nb-NO", new[] { "nob", "nor", "nb", "nno" }),
        new(Language.Finnish, "fi", "fin", "Финский", "fi-FI", new[] { "fin" }),
        new(Language.Hungarian, "hu", "hun", "Венгерский", "hu-HU", new[] { "hun" }),
        new(Language.Romanian, "ro", "ron", "Румынский", "ro-RO", new[] { "ron", "rum" }),
        new(Language.Bulgarian, "bg", "bul", "Болгарский", "bg-BG", new[] { "bul" }),
        new(Language.Greek, "el", "ell", "Греческий", "el-GR", new[] { "ell", "gre" }),
        new(Language.Ukrainian, "uk", "ukr", "Украинский", "uk-UA", new[] { "ukr" }),
        new(Language.Turkish, "tr", "tur", "Турецкий", "tr-TR", new[] { "tur" }),
        new(Language.Croatian, "hr", "hrv", "Хорватский", "hr-HR", new[] { "hrv" }),
        new(Language.Serbian, "sr", "srp_Cyrl", "Сербский", "sr-RS", new[] { "srp", "srp_Cyrl", "srp_Latn" }),
        new(Language.Estonian, "et", "est", "Эстонский", "et-EE", new[] { "est" }),
        new(Language.Latvian, "lv", "lav", "Латышский", "lv-LV", new[] { "lav" }),
        new(Language.Lithuanian, "lt", "lit", "Литовский", "lt-LT", new[] { "lit" }),
        new(Language.Catalan, "ca", "cat", "Каталанский", "ca-ES", new[] { "cat" }),
        new(Language.Icelandic, "is", "isl", "Исландский", "is-IS", new[] { "isl", "ice" }),
        new(Language.Belarusian, "be", "bel", "Белорусский", "be-BY", new[] { "bel" }),
        new(Language.Albanian, "sq", "sqi", "Албанский", "sq-AL", new[] { "sqi", "alb" }),
        new(Language.Slovenian, "sl", "slv", "Словенский", "sl-SI", new[] { "slv" }),
        new(Language.Irish, "ga", "gle", "Ирландский", "ga-IE", new[] { "gle", "iri" }),
        new(Language.Welsh, "cy", "cym", "Валлийский", "cy-GB", new[] { "cym", "wel" }),
        new(Language.Chinese, "zh", "zho", "Китайский", "zh-CN", new[] { "zho", "zho_Hans", "zho_Hant", "cmn", "cmn_Hans", "cmn_Hant", "chi" }),
        new(Language.Japanese, "ja", "jpn", "Японский", "ja-JP", new[] { "jpn", "jap" }),
        new(Language.Arabic, "ar", "ara", "Арабский", "ar-SA", new[] { "ara", "arb" }),
        new(Language.Hindi, "hi", "hin", "Хинди", "hi-IN", new[] { "hin" }),
        new(Language.Bengali, "bn", "ben", "Бенгальский", "bn-BD", new[] { "ben", "bangla" }),
        new(Language.Vietnamese, "vi", "vie", "Вьетнамский", "vi-VN", new[] { "vie" }),
        new(Language.Thai, "th", "tha", "Тайский", "th-TH", new[] { "tha" }),
        new(Language.Indonesian, "id", "ind", "Индонезийский", "id-ID", new[] { "ind" }),
        new(Language.Malay, "ms", "zlm_Latn", "Малайский", "ms-MY", new[] { "msa", "msa_Latn", "zlm", "zlm_Latn", "zsm", "zsm_Latn" }),
        new(Language.Persian, "fa", "pes", "Персидский", "fa-IR", new[] { "pes", "fas", "per" }),
        new(Language.Hebrew, "he", "heb", "Иврит", "he-IL", new[] { "heb", "iw" }),
        new(Language.Urdu, "ur", "urd", "Урду", "ur-PK", new[] { "urd" }),
        new(Language.Tamil, "ta", "tam", "Тамильский", "ta-IN", new[] { "tam" }),
        new(Language.Telugu, "te", "tel", "Телугу", "te-IN", new[] { "tel" }),
        new(Language.Malayalam, "ml", "mal", "Малаялам", "ml-IN", new[] { "mal" }),
        new(Language.Kannada, "kn", "kan", "Каннада", "kn-IN", new[] { "kan" }),
        new(Language.Gujarati, "gu", "guj", "Гуджарати", "gu-IN", new[] { "guj" }),
        new(Language.Marathi, "mr", "mar", "Маратхи", "mr-IN", new[] { "mar" }),
        new(Language.Punjabi, "pa", "pan_Guru", "Панджаби", "pa-IN", new[] { "pan", "pan_Guru", "pnb" }),
        new(Language.Sinhala, "si", "sin", "Сингальский", "si-LK", new[] { "sin" }),
        new(Language.Khmer, "km", "khm", "Кхмерский", "km-KH", new[] { "khm" }),
        new(Language.Lao, "lo", "lao", "Лаосский", "lo-LA", new[] { "lao" }),
        new(Language.Burmese, "my", "mya", "Бирманский", "my-MM", new[] { "mya", "bur" }),
        new(Language.Georgian, "ka", "kat", "Грузинский", "ka-GE", new[] { "kat", "geo" }),
        new(Language.Armenian, "hy", "hye", "Армянский", "hy-AM", new[] { "hye", "arm" }),
        new(Language.Kazakh, "kk", "kaz_Cyrl", "Казахский", "kk-KZ", new[] { "kaz", "kaz_Cyrl" }),
        new(Language.Uzbek, "uz", "uzb_Latn", "Узбекский", "uz-UZ", new[] { "uzb", "uzb_Latn" }),
        new(Language.Azerbaijani, "az", "aze_Latn", "Азербайджанский", "az-AZ", new[] { "aze", "aze_Latn" }),
        new(Language.Mongolian, "mn", "mon", "Монгольский", "mn-MN", new[] { "mon" })
    };

    private static readonly Dictionary<Language, LanguageInfo> ByLanguage = Items.ToDictionary(i => i.Language);
    private static readonly Dictionary<string, Language> ByCode = BuildCodeMap();

    public static IReadOnlyList<LanguageInfo> All => Items;

    public static LanguageInfo Get(Language language) => ByLanguage[language];

    public static bool TryResolve(string? code, out Language language)
    {
        language = default;
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        return ByCode.TryGetValue(code.Trim(), out language);
    }

    private static Dictionary<string, Language> BuildCodeMap()
    {
        var map = new Dictionary<string, Language>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Items)
        {
            map[item.Code] = item.Language;
            map[item.OpusToken] = item.Language;
            foreach (var alias in item.Aliases)
            {
                map[alias] = item.Language;
            }
        }

        return map;
    }
}

public static class LanguageExtensions
{
    public static string ToCode(this Language language) => LanguageCatalog.Get(language).Code;

    public static string ToOpusToken(this Language language) => LanguageCatalog.Get(language).OpusToken;

    public static string ToDisplayName(this Language language) => LanguageCatalog.Get(language).DisplayName;

    public static string ToTtsLocale(this Language language) => LanguageCatalog.Get(language).TtsLocale;

    public static bool TryFromCode(string? code, out Language language) => LanguageCatalog.TryResolve(code, out language);

    public static Language Other(this Language language) =>
        language == Language.English ? Language.Russian : Language.English;
}
