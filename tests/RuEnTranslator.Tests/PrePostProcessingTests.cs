using RuEnTranslator.Core.Services;
using Xunit;

namespace RuEnTranslator.Tests;

public sealed class PrePostProcessingTests
{
    [Theory]
    [InlineData("The team could iron out a few glitches.", "The team could fix a few bugs.")]
    [InlineData("Marketing capitalized on the seasonal buzz.", "Marketing took advantage of the seasonal boom.")]
    [InlineData("The launch could backfire.", "The launch could have the opposite effect.")]
    [InlineData("They were betting that it would work.", "They were counting on the fact that it would work.")]
    [InlineData("We need a seamless experience.", "We need a flawless experience.")]
    [InlineData("It will pay off in the long run.", "It will pay off in the long term.")]
    [InlineData("Backfire is a risk.", "Have the opposite effect is a risk.")]
    public void NormalizesEnglishIdioms(string input, string expected)
    {
        Assert.Equal(expected, EnglishIdiomNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("Несколько сбойов осталось.", "Несколько сбоев осталось.")]
    [InlineData("Сбойов не было.", "Сбоев не было.")]
    [InlineData("Они расчитывают на успех.", "Они рассчитывают на успех.")]
    [InlineData("Это прийдется сделать.", "Это придется сделать.")]
    [InlineData("Вообщем, всё готово.", "В общем, всё готово.")]
    public void FixesRussianModelSpelling(string input, string expected)
    {
        Assert.Equal(expected, RussianPostProcessor.Normalize(input));
    }
}
