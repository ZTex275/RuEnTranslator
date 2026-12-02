#if ANDROID
using Android.OS;
using Microsoft.Maui.ApplicationModel;
using RuEnTranslator.Core.Models;
using AndroidTts = Android.Speech.Tts;
using AndroidLocale = Java.Util.Locale;
using CoreTts = RuEnTranslator.Core.Services.ITextToSpeech;

namespace RuEnTranslator.Maui;

public sealed class AndroidTextToSpeech : Java.Lang.Object, CoreTts, AndroidTts.TextToSpeech.IOnInitListener
{
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private AndroidTts.TextToSpeech? _engine;
    private TaskCompletionSource<bool>? _initCompletion;
    private string? _initError;
    private bool _initialized;

    public async Task SpeakAsync(string text, Language language, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            var engine = _engine ?? throw new InvalidOperationException("Синтезатор речи не запущен.");
            var locale = AndroidLocale.ForLanguageTag(language.ToTtsLocale());
            var availability = engine.SetLanguage(locale);
            if (availability is AndroidTts.LanguageAvailableResult.NotSupported or AndroidTts.LanguageAvailableResult.MissingData)
            {
                engine.SetLanguage(AndroidLocale.Default);
            }

            engine.SetSpeechRate(0.95f);
            engine.Stop();
            engine.Speak(text, AndroidTts.QueueMode.Flush, new Bundle(), Guid.NewGuid().ToString());
        }).ConfigureAwait(false);
    }

    public void OnInit(AndroidTts.OperationResult status)
    {
        if (status == AndroidTts.OperationResult.Success)
        {
            _initCompletion?.TrySetResult(true);
            return;
        }

        _initError = $"Не удалось запустить синтез речи ({status}).";
        _initCompletion?.TrySetResult(false);
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        await _initGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_initialized)
            {
                return;
            }

            if (_initError is not null)
            {
                throw new InvalidOperationException(_initError);
            }

            _initCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                _engine = new AndroidTts.TextToSpeech(Android.App.Application.Context, this);
            }).ConfigureAwait(false);

            var delay = Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            var completed = await Task.WhenAny(_initCompletion.Task, delay).ConfigureAwait(false);
            if (completed != _initCompletion.Task)
            {
                throw new TimeoutException("Синтезатор речи не успел запуститься.");
            }

            if (!await _initCompletion.Task.ConfigureAwait(false))
            {
                throw new InvalidOperationException(_initError ?? "Синтезатор речи недоступен.");
            }

            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_engine is not null)
            {
                _engine.Stop();
                _engine.Shutdown();
                _engine.Dispose();
                _engine = null;
            }

            _initGate.Dispose();
        }

        base.Dispose(disposing);
    }
}
#endif
