using System.Text.Json;
using RuEnTranslator.Core.Engines;
using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Services;

public sealed class ModelRepository
{
    private static readonly TimeSpan RescanInterval = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private readonly string _rootDirectory;
    private IReadOnlyList<MarianModelPaths> _models = Array.Empty<MarianModelPaths>();
    private DateTime _lastScanUtc = DateTime.MinValue;

    public ModelRepository(string rootDirectory)
    {
        _rootDirectory = Path.GetFullPath(rootDirectory);
    }

    public string RootDirectory => _rootDirectory;

    public IReadOnlyList<MarianModelPaths> Models
    {
        get
        {
            lock (_lock)
            {
                if (_models.Count > 0)
                {
                    return _models;
                }

                if (DateTime.UtcNow - _lastScanUtc < RescanInterval)
                {
                    return _models;
                }

                _lastScanUtc = DateTime.UtcNow;
                _models = Discover(_rootDirectory);
                return _models;
            }
        }
    }

    public bool HasAnyModel => Models.Count > 0;

    public MarianModelPaths? FindDirect(Language source, Language target) =>
        Models.FirstOrDefault(m => m.Kind == MarianModelKind.Direct
                                   && m.SourceLanguage == source
                                   && m.TargetLanguage == target);

    public MarianModelPaths? FindMultiToEnglish() =>
        Models.FirstOrDefault(m => m.Kind == MarianModelKind.MultiToEnglish);

    public MarianModelPaths? FindEnglishToMulti() =>
        Models.FirstOrDefault(m => m.Kind == MarianModelKind.EnglishToMulti);

    public IReadOnlyList<MarianModelPaths> Refresh()
    {
        lock (_lock)
        {
            _lastScanUtc = DateTime.UtcNow;
            _models = Discover(_rootDirectory);
            return _models;
        }
    }

    private static IReadOnlyList<MarianModelPaths> Discover(string root)
    {
        if (!Directory.Exists(root))
        {
            return Array.Empty<MarianModelPaths>();
        }

        var result = new List<MarianModelPaths>();
        foreach (var directory in Directory.EnumerateDirectories(root).OrderBy(d => d, StringComparer.Ordinal))
        {
            var model = CreateModel(directory);
            if (model is not null && model.IsComplete)
            {
                result.Add(model);
            }
        }

        return result;
    }

    private static MarianModelPaths? CreateModel(string directory)
    {
        var pair = ReadTokenizerConfig(directory) ?? ParseDirectoryName(directory);
        if (pair is null)
        {
            return null;
        }

        var (sourceCode, targetCode) = pair.Value;

        if (IsMultilingual(sourceCode) && IsEnglish(targetCode))
        {
            return new MarianModelPaths
            {
                Directory = directory,
                Kind = MarianModelKind.MultiToEnglish,
                SourceLanguage = Language.English,
                TargetLanguage = Language.English
            };
        }

        if (IsEnglish(sourceCode) && IsMultilingual(targetCode))
        {
            return new MarianModelPaths
            {
                Directory = directory,
                Kind = MarianModelKind.EnglishToMulti,
                SourceLanguage = Language.English,
                TargetLanguage = Language.English
            };
        }

        if (LanguageExtensions.TryFromCode(sourceCode, out var source) &&
            LanguageExtensions.TryFromCode(targetCode, out var target) &&
            source != target)
        {
            return new MarianModelPaths
            {
                Directory = directory,
                Kind = MarianModelKind.Direct,
                SourceLanguage = source,
                TargetLanguage = target
            };
        }

        return null;
    }

    private static bool IsMultilingual(string? code) =>
        string.Equals(code?.Trim(), "mul", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code?.Trim(), "multi", StringComparison.OrdinalIgnoreCase);

    private static bool IsEnglish(string? code) =>
        string.Equals(code?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code?.Trim(), "eng", StringComparison.OrdinalIgnoreCase);

    private static (string Source, string Target)? ReadTokenizerConfig(string directory)
    {
        var tokenizerConfig = Path.Combine(directory, "tokenizer_config.json");
        if (!File.Exists(tokenizerConfig))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(tokenizerConfig);
            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.TryGetProperty("source_lang", out var sourceElement) &&
                document.RootElement.TryGetProperty("target_lang", out var targetElement))
            {
                var source = sourceElement.GetString();
                var target = targetElement.GetString();
                if (!string.IsNullOrWhiteSpace(source) && !string.IsNullOrWhiteSpace(target))
                {
                    return (source, target);
                }
            }
        }
        catch (JsonException)
        {
            // Fall back to parsing the directory name.
        }

        return null;
    }

    private static (string Source, string Target)? ParseDirectoryName(string directory)
    {
        var name = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (name.Contains("-en-mul", StringComparison.OrdinalIgnoreCase) &&
            name.Contains("opus-mt", StringComparison.OrdinalIgnoreCase))
        {
            return ("eng", "mul");
        }

        if (name.Contains("-mul-en", StringComparison.OrdinalIgnoreCase) &&
            name.Contains("opus-mt", StringComparison.OrdinalIgnoreCase))
        {
            return ("mul", "eng");
        }

        var parts = name.Split('-', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var left = parts[i];
            var right = parts[i + 1];
            if ((IsEnglish(left) && IsMultilingual(right)) ||
                (IsMultilingual(left) && IsEnglish(right)) ||
                (LanguageExtensions.TryFromCode(left, out var source) &&
                 LanguageExtensions.TryFromCode(right, out var target) &&
                 source != target))
            {
                return (left, right);
            }
        }

        return null;
    }
}
