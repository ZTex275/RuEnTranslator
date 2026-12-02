using RuEnTranslator.Core.Models;
using RuEnTranslator.Core.Services;
using Xunit;

namespace RuEnTranslator.Tests;

public sealed class LanguageSupportTests
{
    [Theory]
    [InlineData("Hello, how are you?", Language.English)]
    [InlineData("Привет, как дела?", Language.Russian)]
    [InlineData("Guten Morgen, wie geht es dir?", Language.German)]
    [InlineData("Bonjour, comment allez-vous ?", Language.French)]
    [InlineData("Hola, ¿cómo estás?", Language.Spanish)]
    [InlineData("Ciao, come stai?", Language.Italian)]
    [InlineData("Olá, como você está?", Language.Portuguese)]
    [InlineData("你好，你好吗？", Language.Chinese)]
    [InlineData("こんにちは、元気ですか？", Language.Japanese)]
    [InlineData("مرحبا، كيف حالك؟", Language.Arabic)]
    public void DetectsLanguage(string text, Language expected)
    {
        Assert.Equal(expected, LanguageDetector.Detect(text));
    }

    [Theory]
    [InlineData("de", Language.German)]
    [InlineData("fra", Language.French)]
    [InlineData("zh", Language.Chinese)]
    [InlineData("zho_Hans", Language.Chinese)]
    [InlineData("ja", Language.Japanese)]
    public void ResolvesLanguageCodes(string code, Language expected)
    {
        Assert.True(LanguageExtensions.TryFromCode(code, out var language));
        Assert.Equal(expected, language);
    }

    [Fact]
    public void ChineseUsesOpusTokenSupportedByMultilingualModel()
    {
        Assert.Equal("zho", Language.Chinese.ToOpusToken());
    }

    [Fact]
    public void EveryLanguageHasUniqueCode()
    {
        var codes = LanguageCatalog.All.Select(item => item.Code).ToArray();
        Assert.Equal(codes.Length, codes.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
