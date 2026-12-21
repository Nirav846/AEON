using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ClipboardTextFormatterTests
{
    [Fact]
    public void DayWorkout_FormatsTitleBlocksExercises()
    {
        var w = new DayWorkout
        {
            Name = "Chest Day",
            MuscleGroup = "Chest",
            Blocks = new List<DayWorkoutBlock>
            {
                new() { Type = "Warm-Up Pump", Exercises = new List<DayWorkoutExercise>{ new(){ Name="Push-Ups", Rx="2 x 15", Rest="30s", Note="Easy" } } },
                new() { Type = "Heavy Compound", Exercises = new List<DayWorkoutExercise>{ new(){ Name="Bench Press", Rx="4 x 6-8", Rest="2-3 min" } } }
            }
        };
        var text = ClipboardTextFormatter.ForDayWorkout(w);
        var expected = "Chest Day\n[Warm-Up Pump]\n1. Push-Ups - 2 x 15 | Rest: 30s | Note: Easy\n[Heavy Compound]\n2. Bench Press - 4 x 6-8 | Rest: 2-3 min";
        Assert.Equal(expected.Replace("\r\n","\n"), text.Replace("\r\n","\n"));
    }

    [Fact]
    public void ProgramDay_V2_ShowsWeekRulesSectionsAndSelectedWeekRx()
    {
        var bundle = new Bundle { Complexes = new List<Complex>{ new Complex{ Id=1, Name="Squat", Sport="Bodybuilding", Role="All", Category="Knee Dom", Focus="f", Execution="e", Swap="s", Status="approved" } } };
        var program = new Program {
            Name="P1",
            WeekRules = new List<string>{"Use RPE."},
            Weeks = new List<ProgramWeek>{ new(){ Week=1, Label="Build" }, new(){ Week=2, Label="Deload" } },
            Waves = new List<ProgramWave>{ new(){ Key="main", Weeks=new List<string>{"4 x 5","3 x 3"} } },
            Sessions = new List<ProgramSession>{ new(){ Name="Day A", Entries = new List<ProgramEntry>{
                new(){ Kind="exercise", Name="Trap Bar Deadlift", Rx="4 x 5", Wave="main", Section="Strength", Rest="2 min", Note="Brace" },
                new(){ Kind="complex", Id=1, Rx="3 x 5", Section="Power" }
            } } }
        };

        var text = ClipboardTextFormatter.ForProgramDay(program, program.Sessions[0], bundle, 2);

        Assert.Contains("P1 - Day A", text);
        Assert.Contains("Wk 2 Deload", text);
        Assert.Contains("Week rules:", text);
        Assert.Contains("- Use RPE.", text);
        Assert.Contains("[Strength]", text);
        Assert.Contains("1. Trap Bar Deadlift - 3 x 3 | Rest: 2 min | Note: Brace", text);
        Assert.Contains("[Power]", text);
        Assert.Contains("2. Squat - 3 x 5", text);
    }

    [Fact]
    public void ProgramDay_UsesResolvedNamesAndRx()
    {
        var bundle = new Bundle { Complexes = new List<Complex>{ new Complex{ Id=1, Name="Squat", Sport="Bodybuilding", Role="All", Category="Knee Dom", Focus="f", Execution="e", Swap="s", Equipment=new List<string>{"Barbell"}, Status="approved"} }, Conditioning = new List<ConditioningProtocol>() };
        var program = new Program { Name="Prog" };
        var session = new ProgramSession { Name="Day A", Entries = new List<ProgramEntry>{ new ProgramEntry{ Kind="complex", Id=1, Rx="3 x 5", Note="Brace" } } };
        var text = ClipboardTextFormatter.ForProgramDay(program, session, bundle);
        Assert.Contains("Prog - Day A", text);
        Assert.Contains("1. Squat - 3 x 5 | Note: Brace", text);
    }
}
