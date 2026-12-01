using Microsoft.Maui.Storage;

namespace RuEnTranslator.Maui;

internal static class ModelInstaller
{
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
        "opus-mt-en-ru/onnx/decoder_model_quantized.onnx"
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
            foreach (var relativePath in ModelFiles)
            {
                var targetPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                using var source = FileSystem.OpenAppPackageFileAsync("models/" + relativePath)
                    .GetAwaiter()
                    .GetResult();
                using var target = File.Create(targetPath);
                source.CopyTo(target);
            }

            _modelsRoot = root;
            return root;
        }
    }
}
