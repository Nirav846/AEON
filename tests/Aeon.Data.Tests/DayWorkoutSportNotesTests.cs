using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class DayWorkoutSportNotesTests
{
    private static DayWorkoutExercise ExerciseWithNotes() => new()
    {
        Name = "Lateral Bound to Stick",
        Rx = "4 x 3 each side",
        SportNotes = new Dictionary<string, string>
        {
            ["Badminton"] = "Stick, then push straight back",
            ["Tennis"] = "Long bound, stick 2 s",
            ["Pickleball"] = "Short bound, land low in ready position",
        }
    };

    [Fact]
    public void TweakLines_All_ReturnsFixedSportOrder()
    {
        var lines = DayWorkoutSportNotes.TweakLines(ExerciseWithNotes(), "All");
        Assert.Equal(new[]
        {
            "Tennis: Long bound, stick 2 s",
            "Pickleball: Short bound, land low in ready position",
            "Badminton: Stick, then push straight back",
        }, lines);
    }

    [Theory]
    [InlineData("Tennis", "Tennis: Long bound, stick 2 s")]
    [InlineData("Pickleball", "Pickleball: Short bound, land low in ready position")]
    [InlineData("Badminton", "Badminton: Stick, then push straight back")]
    public void TweakLines_OneSport_ReturnsOnlyThatSport(string sport, string expected)
    {
        Assert.Equal(new[] { expected }, DayWorkoutSportNotes.TweakLines(ExerciseWithNotes(), sport));
    }

    [Fact]
    public void TweakLines_None_ReturnsEmpty()
    {
        Assert.Empty(DayWorkoutSportNotes.TweakLines(null, "All"));
        Assert.Empty(DayWorkoutSportNotes.TweakLines(new DayWorkoutExercise { Name = "X", Rx = "3x8" }, "All"));
        Assert.Empty(DayWorkoutSportNotes.TweakLines(ExerciseWithNotes(), "Cricket"));
        Assert.Empty(DayWorkoutSportNotes.TweakLines(new DayWorkoutExercise
        {
            Name = "X", Rx = "3x8",
            SportNotes = new Dictionary<string, string> { ["Pickleball"] = "Pause 2 s" }
        }, "Tennis"));
    }

    [Fact]
    public void Clipboard_IncludesTweakLinesForSelectedSport_DefaultAll()
    {
        var w = new DayWorkout
        {
            Id = 73,
            Name = "Court: Lateral Push-Off and Brake",
            MuscleGroup = "Court",
            Sports = new List<string> { "Tennis", "Pickleball", "Badminton" },
            Status = "approved",
            Blocks = new List<DayWorkoutBlock>
            {
                new()
                {
                    Type = "Power",
                    Exercises = new List<DayWorkoutExercise> { ExerciseWithNotes() }
                }
            }
        };

        var all = ClipboardTextFormatter.ForDayWorkout(w);
        Assert.Equal(
            "Court: Lateral Push-Off and Brake\n[Power]\n1. Lateral Bound to Stick - 4 x 3 each side\n" +
            "   Tennis: Long bound, stick 2 s\n" +
            "   Pickleball: Short bound, land low in ready position\n" +
            "   Badminton: Stick, then push straight back",
            all.Replace("\r\n", "\n"));

        var pickleball = ClipboardTextFormatter.ForDayWorkout(w, "Pickleball");
        Assert.Equal(
            "Court: Lateral Push-Off and Brake\n[Power]\n1. Lateral Bound to Stick - 4 x 3 each side\n" +
            "   Pickleball: Short bound, land low in ready position",
            pickleball.Replace("\r\n", "\n"));

        var none = ClipboardTextFormatter.ForDayWorkout(w, "Tennis");
        Assert.DoesNotContain("Pickleball:", none);
    }
}
