using Microsoft.Extensions.Logging;
using RuEnTranslator.Core;
using RuEnTranslator.Core.Services;
using RuEnTranslator.SharedUI.Services;
using CoreTts = RuEnTranslator.Core.Services.ITextToSpeech;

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
        builder.Services.AddSingleton<CoreTts, AndroidTextToSpeech>();
#else
        builder.Services.AddSingleton<CoreTts, JsTextToSpeech>();
#endif

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
