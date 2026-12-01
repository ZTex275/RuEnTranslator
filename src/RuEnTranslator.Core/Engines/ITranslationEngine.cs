using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Engines;

public interface ITranslationEngine
{
    string Id { get; }

    string DisplayName { get; }

    Language SourceLanguage { get; }

    Language TargetLanguage { get; }

    bool IsAvailable { get; }

    Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken = default);
}

public sealed class TranslationUnavailableException : Exception
{
    public TranslationUnavailableException(string message) : base(message)
    {
    }
}
