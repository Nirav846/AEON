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

        var groups = DayWorkoutBrowseQuery.GroupsForSelection(items, "Chest", null, pins);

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

        var groups = ProgramBrowseQuery.GroupsForSelection(programs, "All", "All", null, null);

        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void ProgramSelection_SpecificDays_FiltersAndPinsFirst()
    {
        var p1 = Prog(1, "A Plan", 4, sport: "Cricket");
        var p2 = Prog(2, "B Plan", 4, sport: "Tennis");
        var p3 = Prog(3, "C Plan", 5, sport: "Cricket");
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, "B Plan") };

        var groups = ProgramBrowseQuery.GroupsForSelection(new[] { p1, p2, p3 }, "All", "4", null, pins);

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

    [Fact]
    public void DayWorkoutDropdownOptions_AndLabel_UseSelectionAndCount()
    {
        var items = new List<DayWorkout>
        {
            DW(1, "A", "Legs"),
            DW(2, "B", "Chest"),
            DW(3, "C", "Legs"),
        };

        var options = DayWorkoutBrowseQuery.DropdownOptions(items);

        Assert.Equal(new[] { "All", "Chest", "Legs" }, options.Select(o => o.Key).ToArray());
        Assert.Equal("Group: Chest (1)", DayWorkoutBrowseQuery.DropdownButtonLabel("Chest", options));
        Assert.Equal("Group: All (3)", DayWorkoutBrowseQuery.DropdownButtonLabel("missing", options));
    }

    [Fact]
    public void DayWorkoutGroups_Order_FatLossAfterCourt()
    {
        var workouts = new[]
        {
            new DayWorkout { Id = 1, Name = "C1", MuscleGroup = "Conditioning", Status = "approved" },
            new DayWorkout { Id = 2, Name = "F1", MuscleGroup = "Fat Loss", Status = "approved" },
            new DayWorkout { Id = 3, Name = "Court1", MuscleGroup = "Court", Status = "approved" },
            new DayWorkout { Id = 4, Name = "Full1", MuscleGroup = "Full Body", Status = "approved" },
        };

        var groups = DayWorkoutBrowseQuery.Groups(workouts);
        Assert.Equal(new[] { "Full Body", "Court", "Fat Loss", "Conditioning" }, groups.Select(g => g.Header).ToArray());
    }

    [Fact]
    public void ProgramSportOptions_BuiltFromData_WithAllAndRoleLabels()
    {
        var programs = new List<Program>
        {
            Prog(1, "A", 4, sport: "Tennis"),
            Prog(2, "B", 4, sport: "Tennis"),
            Prog(3, "C", 3, sport: "Pickleball"),
            Prog(4, "D", 3, sport: "Cricket", role: "Batsman"),
        };

        var options = ProgramBrowseQuery.SportOptions(programs);

        Assert.Equal(new[] { "All", "Cricket · Batsman", "Pickleball", "Tennis" }, options.Select(o => o.Label).ToArray());
        Assert.Equal(new[] { "All", "Cricket · Batsman", "Pickleball", "Tennis" }, options.Select(o => o.Key).ToArray());
        Assert.Equal(new[] { 4, 1, 1, 2 }, options.Select(o => o.Count).ToArray());
        Assert.Equal("Sport: Tennis (2)", ProgramBrowseQuery.SportDropdownLabel("Tennis", options));
        Assert.Equal("Sport: All (4)", ProgramBrowseQuery.SportDropdownLabel("Nope", options));
    }

    [Fact]
    public void ProgramDayChips_ScopedToSelectedSport_AndUnknownFallsBack()
    {
        var programs = new List<Program>
        {
            Prog(1, "A", 4, sport: "Tennis"),
            Prog(2, "B", 5, sport: "Tennis"),
            Prog(3, "C", 3, sport: "Pickleball"),
        };

        var tennis = ProgramBrowseQuery.DayChipsForSport(programs, "Tennis");
        Assert.Equal(new[] { "All", "4 days", "5 days" }, tennis.Select(c => c.Label).ToArray());
        Assert.Equal(new[] { 2, 1, 1 }, tennis.Select(c => c.Count).ToArray());

        var all = ProgramBrowseQuery.DayChipsForSport(programs, "Unknown");
        Assert.Equal(new[] { "All", "3 days", "4 days", "5 days" }, all.Select(c => c.Label).ToArray());
    }

    [Fact]
    public void ProgramGroupsForSelection_SportAndDays_FilterPins_ResetHandledByNormalize()
    {
        var p1 = Prog(1, "A Plan", 4, sport: "Tennis");
        var p2 = Prog(2, "B Plan", 4, sport: "Tennis");
        var p3 = Prog(3, "C Plan", 3, sport: "Pickleball");
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, "B Plan") };

        var groups = ProgramBrowseQuery.GroupsForSelection(new[] { p1, p2, p3 }, "Tennis", "4", null, pins);

        var group = Assert.Single(groups);
        Assert.Equal("4 days", group.Header);
        Assert.Equal(new[] { "B Plan", "A Plan" }, group.Items.Select(x => x.Program.Name).ToArray());
        Assert.True(group.Items[0].IsPinned);

        var normalized = ProgramBrowseQuery.NormalizeSelection("5", ProgramBrowseQuery.DayChipsForSport(new[] { p3 }, "Pickleball"));
        Assert.Equal("All", normalized);
    }

    private static Program Prog(int id, string name, int days, string sport = "Bodybuilding", string role = "All") => new()
    {
        Id = id,
        Name = name,
        Sport = sport,
        Role = role,
        Status = "approved",
        Goals = new List<string> { "muscle gain" },
        Sessions = Enumerable.Range(1, days).Select(i => new ProgramSession { Name = $"Day {i}", Entries = new List<ProgramEntry>() }).ToList()
    };
}
