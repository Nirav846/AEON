using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ProgramV2SearchTests
{
    [Fact]
    public void Search_Matches_Program_ExerciseName_And_WeekRules()
    {
        var bundle = new Bundle
        {
            Programs = new List<Program>
            {
                new()
                {
                    Id = 9, Name = "Strength Block", Sport = "Cricket", Role = "All", Goals = new List<string>{"strength"}, Summary = "s", Status = "approved",
                    WeekRules = new List<string>{ "Use RPE to cap load." },
                    Sessions = new List<ProgramSession>{ new(){ Name="Day 1", Focus="Lower", Entries = new List<ProgramEntry>{ new(){ Kind="exercise", Name="Trap Bar Deadlift", Rx="4 x 5" }, new(){ Kind="complex", Id=1, Rx="3x5" } } } }
                }
            },
            Complexes = new List<Complex>{ new Complex{ Id=1, Name="Squat", Sport="Cricket", Role="All", Category="Knee Dom", Focus="f", Execution="e", Swap="s", Status="approved" } }
        };

        var byExercise = GlobalSearch.Search(bundle, "trap bar");
        Assert.Contains(byExercise.Groups.SelectMany(g => g.Items), i => i.Kind == GlobalSearchKind.Program && i.Title == "Strength Block");

        var byRule = GlobalSearch.Search(bundle, "RPE cap");
        Assert.Contains(byRule.Groups.SelectMany(g => g.Items), i => i.Kind == GlobalSearchKind.Program && i.Title == "Strength Block");
    }
}
