using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public sealed class ThemeChoiceTests
{
    [Theory]
    [InlineData(null, ThemeChoice.System)]
    [InlineData("", ThemeChoice.System)]
    [InlineData("   ", ThemeChoice.System)]
    [InlineData("unknown", ThemeChoice.System)]
    [InlineData("SYSTEM", ThemeChoice.System)]
    [InlineData("light", ThemeChoice.Light)]
    [InlineData("Dark", ThemeChoice.Dark)]
    [InlineData("true_black", ThemeChoice.TrueBlack)]
    [InlineData(" TRUE_BLACK ", ThemeChoice.TrueBlack)]
    public void Parse_ReturnsExpected(string? value, ThemeChoice expected)
    {
        Assert.Equal(expected, ThemeChoiceParser.Parse(value));
    }

    [Theory]
    [InlineData(ThemeChoice.System, "system")]
    [InlineData(ThemeChoice.Light, "light")]
    [InlineData(ThemeChoice.Dark, "dark")]
    [InlineData(ThemeChoice.TrueBlack, "true_black")]
    public void ToStorageValue_RoundTrips(ThemeChoice choice, string expected)
    {
        var stored = ThemeChoiceParser.ToStorageValue(choice);
        Assert.Equal(expected, stored);
        Assert.Equal(choice, ThemeChoiceParser.Parse(stored));
    }
}
