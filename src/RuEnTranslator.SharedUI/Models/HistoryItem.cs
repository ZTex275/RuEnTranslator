namespace RuEnTranslator.SharedUI.Models;

public sealed class HistoryItem
{
    public string SourceText { get; set; } = string.Empty;

    public string TranslatedText { get; set; } = string.Empty;

    public string SourceLanguage { get; set; } = "ru";

    public string TargetLanguage { get; set; } = "en";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
