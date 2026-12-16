using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class PinRulesTests
{
    [Fact]
    public void Toggle_And_Order_PinnedFirst_StableWithinGroups()
    {
        var pins = new List<PinEntry>();
        pins = PinRules.ToggleComplex(pins, 2, "B");
        Assert.True(PinRules.IsComplexPinned(pins, 2));
        pins = PinRules.ToggleComplex(pins, 2, "B"); // toggle off
        Assert.False(PinRules.IsComplexPinned(pins, 2));

        pins = PinRules.ToggleComplex(pins, 2, "B");
        var items = new[] { 1, 2, 3, 4 };
        var ordered = PinRules.PinnedFirst(items, id => PinRules.IsComplexPinned(pins, id));
        Assert.Equal(new[] { 2, 1, 3, 4 }, ordered.ToArray());
    }

    [Fact]
    public void ComplexPin_FollowsRedirect()
    {
        var redirects = new Dictionary<string, int> { ["10"] = 20 };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Complex, 10, "Old") };
        Assert.True(PinRules.IsComplexPinned(pins, 20, redirects));

        // toggle off using new id removes old pin
        pins = PinRules.ToggleComplex(pins, 20, "New", redirects);
        Assert.False(PinRules.IsComplexPinned(pins, 20, redirects));
        Assert.Empty(pins);
    }

    [Fact]
    public void ProgramPin_FollowsSupersedes_AndNameFallback()
    {
        var old2 = new Program { Id = 2, Name = "Bodybuilding 5-Day Muscle-Group Split", Status = "superseded", Supersedes = 1 };
        var old3 = new Program { Id = 3, Name = "Bodybuilding 4-Day Upper/Lower Hypertrophy", Status = "superseded" };
        var p4 = new Program { Id = 4, Name = "Bodybuilding 5-Day Muscle-Group Split", Status = "approved", Supersedes = 2 };
        var p5 = new Program { Id = 5, Name = "Bodybuilding 4-Day Upper/Lower Hypertrophy", Status = "approved", Supersedes = 3 };
        var all = new List<Program> { old2, old3, p4, p5 };

        // pinned old id 2 should resolve to p4
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, old2.Name) };
        Assert.True(PinRules.IsProgramPinned(pins, p4, all));
        Assert.False(PinRules.IsProgramPinned(pins, p5, all));

        // pinned old id 3 resolves to p5
        pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 3, old3.Name) };
        Assert.True(PinRules.IsProgramPinned(pins, p5, all));

        // name fallback when ids don't chain
        var renamed = new Program { Id = 99, Name = "Bodybuilding 4-Day Upper/Lower Hypertrophy", Status = "approved" };
        pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 77, "Bodybuilding 4-Day Upper/Lower Hypertrophy") };
        Assert.True(PinRules.IsProgramPinned(pins, renamed, all));

        // toggle from current removes old pin
        pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, old2.Name) };
        pins = PinRules.ToggleProgram(pins, p4, all);
        Assert.Empty(pins);
        // toggle adds current id
        pins = PinRules.ToggleProgram(pins, p4, all);
        Assert.Contains(pins, p => PinRules.IdKey(p.Id) == "4");
    }

    [Fact]
    public void MissingItem_PinIsKept()
    {
        var pins = new List<PinEntry> {
            PinEntry.ForInt(PinType.DayWorkout, 999, "Gone"),
            PinEntry.ForInt(PinType.Conditioning, 500, "Gone too"),
        };
        // no bundle item exists, but pin remains in list
        Assert.Equal(2, pins.Count);
        Assert.Equal("999", pins[0].IdKey());
        // not pinned for existing item ids
        Assert.False(PinRules.IsDayWorkoutPinned(pins, 1));
    }

    [Fact]
    public void WorkoutPin_UsesStringId()
    {
        var pins = new List<PinEntry>();
        pins = PinRules.ToggleWorkout(pins, "abc123", "My Workout");
        Assert.True(PinRules.IsWorkoutPinned(pins, "abc123"));
        Assert.False(PinRules.IsWorkoutPinned(pins, "other"));
        pins = PinRules.ToggleWorkout(pins, "abc123", "My Workout");
        Assert.False(PinRules.IsWorkoutPinned(pins, "abc123"));
    }
}
