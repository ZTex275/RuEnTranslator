using System.Text.Json;
using RuEnTranslator.Core.Models;

namespace RuEnTranslator.Core.Engines;

public enum MarianModelKind
{
    Direct,
    MultiToEnglish,
    EnglishToMulti
}

public sealed class MarianModelPaths
{
    public required string Directory { get; init; }

    public MarianModelKind Kind { get; init; } = MarianModelKind.Direct;

    public required Language SourceLanguage { get; init; }

    public required Language TargetLanguage { get; init; }

    public string EncoderPath => Path.Combine(Directory, "onnx", "encoder_model_quantized.onnx");

    public string DecoderPath => Path.Combine(Directory, "onnx", "decoder_model_quantized.onnx");

    public string SourceSpmPath => Path.Combine(Directory, "source.spm");

    public string TargetSpmPath => Path.Combine(Directory, "target.spm");

    public string VocabPath => Path.Combine(Directory, "vocab.json");

    public string ConfigPath => Path.Combine(Directory, "config.json");

    public string DirectionId => Kind switch
    {
        MarianModelKind.MultiToEnglish => "mul-en",
        MarianModelKind.EnglishToMulti => "en-mul",
        _ => $"{SourceLanguage.ToCode()}-{TargetLanguage.ToCode()}"
    };

    public bool IsComplete => new[]
    {
        EncoderPath, DecoderPath, SourceSpmPath, TargetSpmPath, VocabPath, ConfigPath
    }.All(File.Exists);

    public MarianConfig LoadConfig()
    {
        if (!File.Exists(ConfigPath))
        {
            return new MarianConfig();
        }

        try
        {
            using var stream = File.OpenRead(ConfigPath);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            return new MarianConfig
            {
                DecoderStartTokenId = ReadInt(root, "decoder_start_token_id", 62517),
                EosTokenId = ReadInt(root, "eos_token_id", 0),
                PadTokenId = ReadInt(root, "pad_token_id", 62517),
                MaxLength = ReadInt(root, "max_length", 512)
            };
        }
        catch (JsonException)
        {
            return new MarianConfig();
        }
    }

    private static int ReadInt(JsonElement root, string name, int fallback) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) ? result : fallback;
}

public sealed record MarianConfig
{
    public int DecoderStartTokenId { get; init; } = 62517;

    public int EosTokenId { get; init; } = 0;

    public int PadTokenId { get; init; } = 62517;

    public int MaxLength { get; init; } = 512;
}
