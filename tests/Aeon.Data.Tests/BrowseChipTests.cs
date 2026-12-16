using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BrowseChipTests
{
    [Fact]
    public void DayWorkoutChips_AllFirst_RequiredOrder_Counts_UnknownLast()
    {
        var items = new List<DayWorkout>
        {
            DW(1, "A", "Legs"),
            DW(2, "B", "Chest"),
            DW(3, "C", "Legs"),
            DW(4, "D", "Neck"), // unknown
            DW(5, "E", "Back"),
            DW(6, "F", "Conditioning"),
        };

        var chips = DayWorkoutBrowseQuery.Chips(items);

        Assert.Equal(
            new[] { "All", "Chest", "Back", "Legs", "Conditioning", "Neck" },
            chips.Select(c => c.Label).ToArray());
        Assert.Equal(new[] { 6, 1, 1, 2, 1, 1 }, chips.Select(c => c.Count).ToArray());
        Assert.Equal("All", chips[0].Key);
    }

    [Fact]
    public void DayWorkoutSelection_All_KeepsGroupedView()
    {
        var items = new List<DayWorkout>
        {
            DW(1, "Bench", "Chest"),
            DW(2, "Row", "Back"),
        };

        var groups = DayWorkoutBrowseQuery.GroupsForSelection(items, "All", null);

        Assert.Equal(2, groups.Count);
        Assert.Equal("Chest", groups[0].Header);
        Assert.Equal("Back", groups[1].Header);
    }

    [Fact]
    public void DayWorkoutSelection_SpecificGroup_FiltersAndPinsFirst()
    {
        var items = new List<DayWorkout>
        {
            DW(1, "A Push", "Chest"),
            DW(2, "B Push", "Chest"),
            DW(3, "Row", "Back"),
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.DayWorkout, 2, "B Push") };

        var groups = DayWorkoutBrowseQuery.GroupsForSelection(items, "Chest", pins);

        var group = Assert.Single(groups);
        Assert.Equal("Chest", group.Header);
        Assert.Equal(new[] { "B Push", "A Push" }, group.Items.Select(x => x.Name).ToArray());
        Assert.True(group.Items[0].IsPinned);
        Assert.False(group.Items[1].IsPinned);
    }

    [Fact]
    public void ProgramChips_AllFirst_DaysFound_WithCounts()
    {
        var programs = new List<Program>
        {
            Prog(1, "A", 4),
            Prog(2, "B", 5),
            Prog(3, "C", 4),
            Prog(4, "D", 3),
        };

        var chips = ProgramBrowseQuery.Chips(programs);

        Assert.Equal(new[] { "All", "3 days", "4 days", "5 days" }, chips.Select(c => c.Label).ToArray());
        Assert.Equal(new[] { "All", "3", "4", "5" }, chips.Select(c => c.Key).ToArray());
        Assert.Equal(new[] { 4, 1, 2, 1 }, chips.Select(c => c.Count).ToArray());
    }

    [Fact]
    public void ProgramSelection_All_KeepsGroupedView()
    {
        var programs = new List<Program>
        {
            Prog(1, "A", 4, sport: "Cricket"),
            Prog(2, "B", 5, sport: "Tennis"),
        };

        var groups = ProgramBrowseQuery.GroupsForSelection(programs, "All", null);

        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void ProgramSelection_SpecificDays_FiltersAndPinsFirst()
    {
        var p1 = Prog(1, "A Plan", 4, sport: "Cricket");
        var p2 = Prog(2, "B Plan", 4, sport: "Tennis");
        var p3 = Prog(3, "C Plan", 5, sport: "Cricket");
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, "B Plan") };

        var groups = ProgramBrowseQuery.GroupsForSelection(new[] { p1, p2, p3 }, "4", pins);

        var group = Assert.Single(groups);
        Assert.Equal("4 days", group.Header);
        Assert.Equal(new[] { "B Plan", "A Plan" }, group.Items.Select(x => x.Program.Name).ToArray());
        Assert.True(group.Items[0].IsPinned);
        Assert.False(group.Items[1].IsPinned);
    }

    private static DayWorkout DW(int id, string name, string muscleGroup) => new()
    {
        Id = id,
        Name = name,
        Status = "approved",
        MuscleGroup = muscleGroup,
        Blocks = new List<DayWorkoutBlock> { new() { Type = "Main", Exercises = new List<DayWorkoutExercise> { new() { Name = "X", Rx = "3x10" } } } }
    };

    private static Program Prog(int id, string name, int days, string sport = "Bodybuilding") => new()
    {
        Id = id,
        Name = name,
        Sport = sport,
        Role = "All",
        Status = "approved",
        Goals = new List<string> { "muscle gain" },
        Sessions = Enumerable.Range(1, days).Select(i => new ProgramSession { Name = $"Day {i}", Entries = new List<ProgramEntry>() }).ToList()
    };
}
