using RuEnTranslator.Core.Models;
using RuEnTranslator.Core.Services;
using Xunit;

namespace RuEnTranslator.Tests;

public sealed class TextSegmenterTests
{
    [Fact]
    public void SplitsSentencesAndKeepsPunctuation()
    {
        var result = TextSegmenter.SplitIntoSentences("Привет, мир! Как дела? Хорошо.");
        Assert.Equal(new[] { "Привет, мир!", "Как дела?", "Хорошо." }, result);
    }

    [Fact]
    public void SplitsLongTextByWords()
    {
        var text = string.Join(' ', Enumerable.Repeat("слово", 40));
        var result = TextSegmenter.SplitIntoSentences(text, maxChars: 30);
        Assert.True(result.Count > 1);
        Assert.All(result, part => Assert.True(part.Length <= 30));
        Assert.Equal(text, string.Join(' ', result));
    }

    [Fact]
    public void DetectsRussianAndEnglish()
    {
        Assert.Equal(Language.Russian, LanguageDetector.Detect("Привет, как дела?"));
        Assert.Equal(Language.English, LanguageDetector.Detect("Hello, how are you?"));
    }
}
