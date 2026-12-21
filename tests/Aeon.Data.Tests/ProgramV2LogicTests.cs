using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ProgramV2LogicTests
{
    [Fact]
    public void WeekSelection_ClampsAndDefaults()
    {
        Assert.Equal(1, ProgramWeekSelection.Normalize(null, 4));
        Assert.Equal(1, ProgramWeekSelection.Normalize(0, 4));
        Assert.Equal(1, ProgramWeekSelection.Normalize(-2, 4));
        Assert.Equal(4, ProgramWeekSelection.Normalize(99, 4));
        Assert.Equal(3, ProgramWeekSelection.Normalize(3, 4));
        Assert.Equal(0, ProgramWeekSelection.ClampIndex(null, 4));
        Assert.Equal(3, ProgramWeekSelection.ClampIndex(99, 4));
    }

    [Fact]
    public void WeekSelection_Label_UsesProgramWeek()
    {
        var program = new Program
        {
            Name = "P",
            Weeks = new List<ProgramWeek>
            {
                new() { Week = 1, Label = "Build" },
                new() { Week = 2, Label = "Deload" },
            }
        };

        Assert.Equal("Wk 1 Build", ProgramWeekSelection.Label(program, 1));
        Assert.Equal("Wk 2 Deload", ProgramWeekSelection.Label(program, 2));
        Assert.Equal("Wk 2 Deload", ProgramWeekSelection.Label(program, 99));
        Assert.Equal("Wk 1 Build", ProgramWeekSelection.Label(program, null));
    }

    [Fact]
    public void Resolver_Exercise_UsesWaveForSelectedWeek()
    {
        var program = new Program
        {
            Name = "P",
            Weeks = new List<ProgramWeek> { new() { Week = 1, Label = "Build" }, new() { Week = 2, Label = "Deload" } },
            Waves = new List<ProgramWave> { new() { Key = "trap_dl", Weeks = new List<string> { "4 x 5 @ RPE 7", "3 x 3 @ RPE 6" } } }
        };
        var entry = new ProgramEntry { Kind = "exercise", Name = "Trap Bar Deadlift", Rx = "4 x 5 @ RPE 7", Wave = "trap_dl", Section = "Strength", Rest = "2-3 min", Note = "Brace" };

        var wk1 = ProgramEntryResolver.Resolve(new Bundle(), entry, program, 1);
        var wk2 = ProgramEntryResolver.Resolve(new Bundle(), entry, program, 2);
        var clamped = ProgramEntryResolver.Resolve(new Bundle(), entry, program, 99);

        Assert.True(wk1.Found);
        Assert.Equal("exercise", wk1.Kind);
        Assert.Equal("Trap Bar Deadlift", wk1.Name);
        Assert.Equal("4 x 5 @ RPE 7", wk1.Rx);
        Assert.Equal("3 x 3 @ RPE 6", wk2.Rx);
        Assert.Equal("3 x 3 @ RPE 6", clamped.Rx);
        Assert.Equal("Strength", wk1.Section);
        Assert.Equal("2-3 min", wk1.Rest);
    }

    [Fact]
    public void CopyPlan_IncludesExerciseEntries_AsTextOnly()
    {
        var bundle = new Bundle { Complexes = new List<Complex> { new() { Id = 1, Name = "Squat", Sport = "Cricket", Role = "All", Category = "Strength", Status = "approved" } } };
        var program = new Program
        {
            Name = "P",
            Sport = "Cricket",
            Weeks = new List<ProgramWeek> { new() { Week = 1, Label = "Build" }, new() { Week = 2, Label = "Deload" } },
            Waves = new List<ProgramWave> { new() { Key = "main", Weeks = new List<string> { "4 x 5", "3 x 3" } } },
            Sessions = new List<ProgramSession>
            {
                new()
                {
                    Name = "Day 1",
                    Focus = "Lower",
                    Entries = new List<ProgramEntry>
                    {
                        new() { Kind = "exercise", Name = "Trap Bar Deadlift", Rx = "4 x 5", Wave = "main", Note = "Brace" },
                        new() { Kind = "complex", Id = 1, Rx = "3 x 5" }
                    }
                }
            }
        };

        var result = ProgramCopyPlan.ForSession(program, 0, bundle, Array.Empty<string>(), 2);

        Assert.Equal(0, result.SkippedCount);
        var workout = Assert.Single(result.Workouts);
        Assert.Equal(2, workout.Entries.Count);
        Assert.Equal("exercise", workout.Entries[0].Kind);
        Assert.Equal(0, workout.Entries[0].RefId);
        Assert.Equal("Trap Bar Deadlift", workout.Entries[0].NameSnapshot);
        Assert.Equal("3 x 3 - Brace", workout.Entries[0].Rx);
        Assert.Equal("complex", workout.Entries[1].Kind);
    }
}
