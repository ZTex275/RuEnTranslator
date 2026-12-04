using Microsoft.Maui.Storage;

namespace RuEnTranslator.Maui;

internal static class ModelInstaller
{
    private const string ReadyMarker = ".models-ready-v4";

    private static readonly object Sync = new();
    private static string? _modelsRoot;

    private static readonly string[] ModelFiles =
    {
        "opus-mt-ru-en/config.json",
        "opus-mt-ru-en/generation_config.json",
        "opus-mt-ru-en/source.spm",
        "opus-mt-ru-en/target.spm",
        "opus-mt-ru-en/tokenizer_config.json",
        "opus-mt-ru-en/vocab.json",
        "opus-mt-ru-en/onnx/encoder_model_quantized.onnx",
        "opus-mt-ru-en/onnx/decoder_model_quantized.onnx",
        "opus-mt-en-ru/config.json",
        "opus-mt-en-ru/generation_config.json",
        "opus-mt-en-ru/source.spm",
        "opus-mt-en-ru/target.spm",
        "opus-mt-en-ru/tokenizer_config.json",
        "opus-mt-en-ru/vocab.json",
        "opus-mt-en-ru/onnx/encoder_model_quantized.onnx",
        "opus-mt-en-ru/onnx/decoder_model_quantized.onnx",
        "opus-mt-mul-en/config.json",
        "opus-mt-mul-en/generation_config.json",
        "opus-mt-mul-en/source.spm",
        "opus-mt-mul-en/target.spm",
        "opus-mt-mul-en/tokenizer_config.json",
        "opus-mt-mul-en/vocab.json",
        "opus-mt-mul-en/onnx/encoder_model_quantized.onnx",
        "opus-mt-mul-en/onnx/decoder_model_quantized.onnx",
        "opus-mt-en-mul/config.json",
        "opus-mt-en-mul/generation_config.json",
        "opus-mt-en-mul/source.spm",
        "opus-mt-en-mul/target.spm",
        "opus-mt-en-mul/tokenizer_config.json",
        "opus-mt-en-mul/vocab.json",
        "opus-mt-en-mul/onnx/encoder_model_quantized.onnx",
        "opus-mt-en-mul/onnx/decoder_model_quantized.onnx"
    };

    public static string EnsureModels()
    {
        lock (Sync)
        {
            if (_modelsRoot is not null)
            {
                return _modelsRoot;
            }

            var root = Path.Combine(FileSystem.AppDataDirectory, "models");
            var marker = Path.Combine(root, ReadyMarker);

            if (!File.Exists(marker) || !ModelFiles.All(file => IsUsable(TargetPath(root, file))))
            {
                ExtractModels(root);
                File.WriteAllText(marker, DateTime.UtcNow.ToString("O"));
            }

            _modelsRoot = root;
            return root;
        }
    }

    private static void ExtractModels(string root)
    {
        foreach (var relativePath in ModelFiles)
        {
            var targetPath = TargetPath(root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

            var tempPath = targetPath + ".tmp";
            using (var source = FileSystem.OpenAppPackageFileAsync("models/" + relativePath)
                       .GetAwaiter()
                       .GetResult())
            using (var target = File.Create(tempPath))
            {
                source.CopyTo(target);
            }

            if (new FileInfo(tempPath).Length == 0)
            {
                File.Delete(tempPath);
                throw new InvalidOperationException($"Не удалось распаковать модель {relativePath}.");
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
    }

    private static string TargetPath(string root, string relativePath) =>
        Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static bool IsUsable(string path) =>
        File.Exists(path) && new FileInfo(path).Length > 0;
}
