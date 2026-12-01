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

    public MarianModelPaths? Find(Language source, Language target) =>
        Models.FirstOrDefault(m => m.SourceLanguage == source && m.TargetLanguage == target);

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
            var languages = ResolveLanguages(directory);
            if (languages is null)
            {
                continue;
            }

            var paths = new MarianModelPaths
            {
                Directory = directory,
                SourceLanguage = languages.Value.Source,
                TargetLanguage = languages.Value.Target
            };

            if (paths.IsComplete)
            {
                result.Add(paths);
            }
        }

        return result;
    }

    private static (Language Source, Language Target)? ResolveLanguages(string directory)
    {
        var tokenizerConfig = Path.Combine(directory, "tokenizer_config.json");
        if (File.Exists(tokenizerConfig))
        {
            try
            {
                using var stream = File.OpenRead(tokenizerConfig);
                using var document = JsonDocument.Parse(stream);
                if (document.RootElement.TryGetProperty("source_lang", out var sourceElement) &&
                    document.RootElement.TryGetProperty("target_lang", out var targetElement) &&
                    LanguageExtensions.TryFromCode(sourceElement.GetString(), out var source) &&
                    LanguageExtensions.TryFromCode(targetElement.GetString(), out var target) &&
                    source != target)
                {
                    return (source, target);
                }
            }
            catch (JsonException)
            {
                // Fall back to parsing the directory name.
            }
        }

        var name = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var parts = name.Split('-', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (LanguageExtensions.TryFromCode(parts[i], out var source) &&
                LanguageExtensions.TryFromCode(parts[i + 1], out var target) &&
                source != target)
            {
                return (source, target);
            }
        }

        return null;
    }
}
