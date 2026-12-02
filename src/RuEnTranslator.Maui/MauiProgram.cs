using Microsoft.Extensions.Logging;
using RuEnTranslator.Core;
using RuEnTranslator.Core.Services;
using RuEnTranslator.SharedUI.Services;

namespace RuEnTranslator.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddRuEnTranslatorCore(options =>
        {
            options.ModelRootDirectory = ModelInstaller.EnsureModels();
        });

#if ANDROID
        builder.Services.AddSingleton<ITextToSpeech, AndroidTextToSpeech>();
#else
        builder.Services.AddSingleton<ITextToSpeech, JsTextToSpeech>();
#endif

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
