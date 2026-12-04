using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RuEnTranslator.Core.Engines;
using RuEnTranslator.Core.Services;

namespace RuEnTranslator.Core;

public sealed class TranslatorCoreOptions
{
    public string ModelRootDirectory { get; set; } = string.Empty;

    public int MaxNewTokens { get; set; } = 384;

    public int MaxSegmentChars { get; set; } = 350;

    public int? IntraOpThreads { get; set; }

    public bool EnableCaching { get; set; } = true;

    public int CacheCapacity { get; set; } = 256;

    public int BeamSize { get; set; } = 3;

    public double LengthPenalty { get; set; } = 1.0;

    public double RepetitionPenalty { get; set; } = 1.1;
}

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddRuEnTranslatorCore(
        this IServiceCollection services,
        Action<TranslatorCoreOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new TranslatorCoreOptions();
        configure(options);

        services.TryAddSingleton<ITextToSpeech, NoopTextToSpeech>();
        services.AddSingleton(new ModelRepository(options.ModelRootDirectory));
        services.AddSingleton(new MarianOnnxEngineOptions
        {
            MaxNewTokens = options.MaxNewTokens,
            MaxSegmentChars = options.MaxSegmentChars,
            IntraOpThreads = options.IntraOpThreads ?? Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
            EnableCaching = options.EnableCaching,
            BeamSize = options.BeamSize,
            LengthPenalty = options.LengthPenalty,
            RepetitionPenalty = options.RepetitionPenalty
        });
        services.AddSingleton(sp => new TranslationService(
            sp.GetRequiredService<ModelRepository>(),
            sp.GetRequiredService<MarianOnnxEngineOptions>(),
            sp.GetService<Microsoft.Extensions.Logging.ILoggerFactory>(),
            options.CacheCapacity));

        return services;
    }
}
