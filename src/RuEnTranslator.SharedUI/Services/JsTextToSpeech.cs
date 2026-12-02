using Microsoft.JSInterop;
using RuEnTranslator.Core.Models;
using RuEnTranslator.Core.Services;

namespace RuEnTranslator.SharedUI.Services;

public sealed class JsTextToSpeech : ITextToSpeech
{
    private readonly IJSRuntime _js;

    public JsTextToSpeech(IJSRuntime js)
    {
        _js = js;
    }

    public async Task SpeakAsync(string text, Language language, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        await _js.InvokeVoidAsync("ruenTranslator.speak", text, language.ToTtsLocale());
    }
}
