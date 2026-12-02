using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Services;

public interface ITextToSpeech
{
    Task SpeakAsync(string text, Language language, CancellationToken cancellationToken = default);
}

public sealed class NoopTextToSpeech : ITextToSpeech
{
    public Task SpeakAsync(string text, Language language, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
