using System.Globalization;
using System.Text;
using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Services;

public static class LanguageDetector
{
    private static readonly Dictionary<Language, HashSet<string>> LatinStopwords = new()
    {
        [Language.English] = Words("the and is are you how what this that with for not have from was were will would can could should hello thanks please good day i a to of in it my me we they he she"),
        [Language.German] = Words("der die das und ist ich du er sie es wir ihr nicht mit für auf ein eine einen dem den des zu wie was wo bitte danke guten tag hallo"),
        [Language.French] = Words("le la les et est je tu il elle nous vous ils elles un une des du de à en pour pas que qui comment merci bonjour allez bien"),
        [Language.Spanish] = Words("el la los las y es yo tú él ella nosotros ustedes un una unos unas de del en para por que como hola gracias buenos días estás está estoy"),
        [Language.Italian] = Words("il lo la i gli le e è io tu lui lei noi voi loro un una di da in per che come ciao grazie buongiorno"),
        [Language.Portuguese] = Words("o a os as e é eu tu ele ela nós vocês um uma de do da em para por que como olá obrigado obrigada bom dia está estou você"),
        [Language.Dutch] = Words("de het een en is ik jij hij zij wij jullie niet met van op te dat wat hoe bedankt hallo goed"),
        [Language.Polish] = Words("i w na z do nie jest to się że ja ty on ona my wy oni jak co dziękuję cześć dzień dobry"),
        [Language.Czech] = Words("a v na se je to že jsem jsi on ona my vy oni jak co děkuji ahoj dobrý den"),
        [Language.Swedish] = Words("och i att det är jag du han hon vi ni de inte med på för som vad hur tack hej god"),
        [Language.Danish] = Words("og i at det er jeg du han hun vi de ikke med på for som hvad hvordan tak hej god"),
        [Language.Norwegian] = Words("og i at det er jeg du han hun vi de ikke med på for som hva hvordan takk hei god"),
        [Language.Finnish] = Words("ja on ei se että minä sinä hän me te he mitä miten kiitos hei hyvää päivää"),
        [Language.Hungarian] = Words("a az és hogy nem van én te ő mi ti ők mit hogyan köszönöm szia jó napot"),
        [Language.Romanian] = Words("și în de la este eu tu el ea noi voi ei nu cu pe ce cum mulțumesc salut bună ziua"),
        [Language.Turkish] = Words("ve bir bu şu o ben sen biz siz onlar değil ile için ne nasıl teşekkürler merhaba günaydın"),
        [Language.Indonesian] = Words("dan yang di ke dari ini itu saya kamu dia kami kita mereka tidak dengan untuk apa bagaimana terima kasih halo selamat pagi"),
        [Language.Vietnamese] = Words("và là của trong một không tôi bạn anh chị em chúng ta họ với để cho gì sao cảm ơn xin chào"),
        [Language.Catalan] = Words("el la els les i és un una de del en per amb no que com gràcies hola bon dia"),
        [Language.Irish] = Words("an na agus ar is le de go mo do ag sin tá conas raibh maith agat dia duit"),
        [Language.Welsh] = Words("y yr a ac mae yn yw i o ni chi am beth sut co ddiolch helo bore da"),
        [Language.Albanian] = Words("dhe është nuk unë ti ai ajo ne ju ata në me për që si faleminderit përshëndetje"),
        [Language.Slovenian] = Words("in je ni se da ne jaz ti on ona mi vi oni kaj kako hvala zdravo dober dan"),
        [Language.Estonian] = Words("ja on ei see ma sa ta me te nad kas kuidas aitäh tere head"),
        [Language.Latvian] = Words("un ir ne es tu viņš viņa mēs jūs viņi ar uz par ko kā paldies sveiki labu dienu"),
        [Language.Lithuanian] = Words("ir yra ne aš tu jis ji mes jūs jie su už kad kas kaip ačiū labas diena"),
        [Language.Icelandic] = Words("og er ekki það ég þú hann hún við þið þeir með á fyrir sem hvað hvernig takk hæ"),
        [Language.Croatian] = Words("i je nije se da ne ja ti on ona mi vi oni što kako hvala zdravo dobar dan"),
        [Language.Serbian] = Words("i je nije se da ne ja ti on ona mi vi oni šta kako hvala zdravo dobar dan"),
        [Language.Bulgarian] = Words("и е не се да аз ти той тя ние вие те какво как благодаря здравей добър ден"),
        [Language.Ukrainian] = Words("і й та є не що як я ти він вона ми ви вони дякую привіт добрий день"),
        [Language.Belarusian] = Words("і ў не што як я ты ён яна мы вы яны дзякуй прывітанне добры дзень")
    };

    private static readonly Language[] LatinLanguagePriority =
    {
        Language.English, Language.German, Language.French, Language.Spanish, Language.Italian,
        Language.Portuguese, Language.Dutch, Language.Polish, Language.Czech, Language.Swedish,
        Language.Danish, Language.Norwegian, Language.Finnish, Language.Hungarian, Language.Romanian,
        Language.Turkish, Language.Indonesian, Language.Vietnamese, Language.Catalan, Language.Croatian,
        Language.Serbian, Language.Bulgarian, Language.Ukrainian, Language.Belarusian, Language.Slovenian,
        Language.Estonian, Language.Latvian, Language.Lithuanian, Language.Icelandic, Language.Irish,
        Language.Welsh, Language.Albanian
    };

    public static Language Detect(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Language.Russian;
        }

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ch in text)
        {
            var script = ScriptOf(ch);
            if (script is null)
            {
                continue;
            }

            counts[script] = counts.TryGetValue(script, out var value) ? value + 1 : 1;
        }

        if (counts.Count == 0)
        {
            return Language.English;
        }

        int Count(string script) => counts.TryGetValue(script, out var value) ? value : 0;

        var kana = Count("hiragana") + Count("katakana");
        var han = Count("han");

        if (kana > 0 || (han > 0 && kana > 0))
        {
            return Language.Japanese;
        }

        if (han > 0 && han >= Count("latin"))
        {
            return Language.Chinese;
        }

        if (Count("hangul") > 0)
        {
            return Language.English;
        }

        if (Count("arabic") > 0)
        {
            if (ContainsAny(text, '\u067E', '\u0686', '\u0698', '\u06AF'))
            {
                return Language.Persian;
            }

            if (ContainsAny(text, '\u0679', '\u0688', '\u0691', '\u06BA', '\u06BE'))
            {
                return Language.Urdu;
            }

            return Language.Arabic;
        }

        var scriptLanguage = DetectByScript(counts, text);
        if (scriptLanguage is not null)
        {
            return scriptLanguage.Value;
        }

        return DetectLatin(text);
    }

    private static Language? DetectByScript(Dictionary<string, int> counts, string text)
    {
        if (counts.ContainsKey("cyrillic"))
        {
            if (ContainsAny(text, '\u0456', '\u0457', '\u0454', '\u0491'))
            {
                return Language.Ukrainian;
            }

            if (ContainsAny(text, '\u045E'))
            {
                return Language.Belarusian;
            }

            if (ContainsAny(text, '\u0452', '\u0458', '\u0459', '\u045A', '\u045B', '\u045F'))
            {
                return Language.Serbian;
            }

            if (ContainsAny(text, '\u0453', '\u045C', '\u0455'))
            {
                return Language.Serbian;
            }

            return Language.Russian;
        }

        if (counts.ContainsKey("greek")) return Language.Greek;
        if (counts.ContainsKey("hebrew")) return Language.Hebrew;
        if (counts.ContainsKey("devanagari")) return Language.Hindi;
        if (counts.ContainsKey("bengali")) return Language.Bengali;
        if (counts.ContainsKey("thai")) return Language.Thai;
        if (counts.ContainsKey("tamil")) return Language.Tamil;
        if (counts.ContainsKey("telugu")) return Language.Telugu;
        if (counts.ContainsKey("kannada")) return Language.Kannada;
        if (counts.ContainsKey("malayalam")) return Language.Malayalam;
        if (counts.ContainsKey("gujarati")) return Language.Gujarati;
        if (counts.ContainsKey("gurmukhi")) return Language.Punjabi;
        if (counts.ContainsKey("sinhala")) return Language.Sinhala;
        if (counts.ContainsKey("khmer")) return Language.Khmer;
        if (counts.ContainsKey("lao")) return Language.Lao;
        if (counts.ContainsKey("myanmar")) return Language.Burmese;
        if (counts.ContainsKey("georgian")) return Language.Georgian;
        if (counts.ContainsKey("armenian")) return Language.Armenian;

        return null;
    }

    private static Language DetectLatin(string text)
    {
        var words = TokenizeLatin(text);
        if (words.Count == 0)
        {
            return Language.English;
        }

        Language best = Language.English;
        var bestScore = 0;

        foreach (var language in LatinLanguagePriority)
        {
            if (!LatinStopwords.TryGetValue(language, out var stopwords))
            {
                continue;
            }

            var score = words.Count(stopwords.Contains);
            if (score > bestScore)
            {
                bestScore = score;
                best = language;
            }
        }

        return best;
    }

    private static bool ContainsAny(string text, params char[] characters)
    {
        foreach (var ch in text)
        {
            foreach (var candidate in characters)
            {
                if (ch == candidate)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<string> TokenizeLatin(string text)
    {
        var words = new List<string>();
        var builder = new StringBuilder();

        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetter(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
                continue;
            }

            if (builder.Length > 0)
            {
                words.Add(builder.ToString());
                builder.Clear();
            }
        }

        if (builder.Length > 0)
        {
            words.Add(builder.ToString());
        }

        return words;
    }

    private static string NormalizeWord(string word)
    {
        var builder = new StringBuilder(word.Length);
        foreach (var ch in word.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    private static HashSet<string> Words(string value) =>
        new(
            value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeWord)
                .Where(word => word.Length > 0),
            StringComparer.Ordinal);

    private static string? ScriptOf(char ch)
    {
        if (ch is >= '\u0400' and <= '\u04FF') return "cyrillic";
        if (ch is >= 'A' and <= 'Z' or >= 'a' and <= 'z') return "latin";
        if (ch is >= '\u3040' and <= '\u309F') return "hiragana";
        if (ch is >= '\u30A0' and <= '\u30FF') return "katakana";
        if (ch is >= '\u4E00' and <= '\u9FFF') return "han";
        if (ch is >= '\uAC00' and <= '\uD7AF') return "hangul";
        if (ch is >= '\u0600' and <= '\u06FF') return "arabic";
        if (ch is >= '\u0370' and <= '\u03FF') return "greek";
        if (ch is >= '\u0590' and <= '\u05FF') return "hebrew";
        if (ch is >= '\u0900' and <= '\u097F') return "devanagari";
        if (ch is >= '\u0980' and <= '\u09FF') return "bengali";
        if (ch is >= '\u0E00' and <= '\u0E7F') return "thai";
        if (ch is >= '\u0B80' and <= '\u0BFF') return "tamil";
        if (ch is >= '\u0C00' and <= '\u0C7F') return "telugu";
        if (ch is >= '\u0C80' and <= '\u0CFF') return "kannada";
        if (ch is >= '\u0D00' and <= '\u0D7F') return "malayalam";
        if (ch is >= '\u0A80' and <= '\u0AFF') return "gujarati";
        if (ch is >= '\u0A00' and <= '\u0A7F') return "gurmukhi";
        if (ch is >= '\u0D80' and <= '\u0DFF') return "sinhala";
        if (ch is >= '\u1780' and <= '\u17FF') return "khmer";
        if (ch is >= '\u0E80' and <= '\u0EFF') return "lao";
        if (ch is >= '\u1000' and <= '\u109F') return "myanmar";
        if (ch is >= '\u10A0' and <= '\u10FF') return "georgian";
        if (ch is >= '\u0530' and <= '\u058F') return "armenian";
        return null;
    }
}
