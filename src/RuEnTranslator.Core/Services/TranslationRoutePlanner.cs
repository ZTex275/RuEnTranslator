using RuEnTranslator.Core.Engines;
using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Services;

public sealed record TranslationStep(
    MarianModelPaths Model,
    Language SourceLanguage,
    Language TargetLanguage);

public static class TranslationRoutePlanner
{
    public static bool HasRoute(ModelRepository repository, Language source, Language target) =>
        Build(repository, source, target) is not null;

    public static IReadOnlyList<TranslationStep>? Build(
        ModelRepository repository,
        Language source,
        Language target)
    {
        ArgumentNullException.ThrowIfNull(repository);

        if (source == target)
        {
            return Array.Empty<TranslationStep>();
        }

        var direct = repository.FindDirect(source, target);
        if (direct is not null)
        {
            return new[] { new TranslationStep(direct, source, target) };
        }

        if (target == Language.English)
        {
            var toEnglish = repository.FindDirect(source, Language.English)
                            ?? repository.FindMultiToEnglish();
            return toEnglish is null
                ? null
                : new[] { new TranslationStep(toEnglish, source, Language.English) };
        }

        if (source == Language.English)
        {
            var fromEnglish = repository.FindDirect(Language.English, target)
                              ?? repository.FindEnglishToMulti();
            return fromEnglish is null
                ? null
                : new[] { new TranslationStep(fromEnglish, Language.English, target) };
        }

        var first = repository.FindDirect(source, Language.English)
                    ?? repository.FindMultiToEnglish();
        var second = repository.FindDirect(Language.English, target)
                     ?? repository.FindEnglishToMulti();

        if (first is null || second is null)
        {
            return null;
        }

        return new[]
        {
            new TranslationStep(first, source, Language.English),
            new TranslationStep(second, Language.English, target)
        };
    }
}
