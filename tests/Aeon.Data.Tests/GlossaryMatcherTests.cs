using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class GlossaryMatcherTests
{
    private static readonly List<GlossaryEntry> Entries = new()
    {
        new() { Name = "Copenhagen Adduction", Aliases = new() { "Copenhagen" }, Cue = "a" },
        new() { Name = "Short-Lever Copenhagen", Cue = "b" },
        new() { Name = "Drop Set", Cue = "c" },
    };

    private static string Names(params string[] texts)
        => string.Join("|", GlossaryMatcher.Find(Entries, texts).Select(e => e.Name));

    [Fact]
    public void LongerTermWins() => Assert.Equal("Short-Lever Copenhagen", Names("Short lever Copenhagen plank"));

    [Fact]
    public void MatchesPluralsAndKeepsMentionOrder()
        => Assert.Equal("Drop Set|Copenhagen Adduction", Names("Two drop sets", "then Copenhagen"));

    [Fact]
    public void DoesNotMatchInsideWordsOrAcrossLabels()
        => Assert.Equal("", Names("Backdrop setting", "Drop", "Set"));
}
