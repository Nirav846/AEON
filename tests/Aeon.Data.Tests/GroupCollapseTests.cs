using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class GroupCollapseTests
{
    [Fact]
    public void DefaultExpanded_AllSelection_OnlyPinned()
    {
        Assert.False(GroupCollapse.DefaultExpanded("Chest & Triceps", isAllSelection: true));
        Assert.False(GroupCollapse.DefaultExpanded("Cricket · Pacer", isAllSelection: true));
        Assert.True(GroupCollapse.DefaultExpanded(GroupCollapse.PinnedHeader, isAllSelection: true));
    }

    [Fact]
    public void DefaultExpanded_SpecificSelection_Expanded()
    {
        Assert.True(GroupCollapse.DefaultExpanded("Chest & Triceps", isAllSelection: false));
        Assert.True(GroupCollapse.DefaultExpanded("Cricket · Pacer", isAllSelection: false));
        Assert.True(GroupCollapse.DefaultExpanded(GroupCollapse.PinnedHeader, isAllSelection: false));
    }

    [Fact]
    public void Resolve_UsesOverride_WhenPresent()
    {
        var overrides = new Dictionary<string, bool> { ["Chest"] = true, ["Back"] = false };
        Assert.True(GroupCollapse.Resolve("Chest", isAllSelection: true, overrides));
        Assert.False(GroupCollapse.Resolve("Back", isAllSelection: false, overrides));
        Assert.False(GroupCollapse.Resolve("Legs", isAllSelection: true, overrides));
        Assert.True(GroupCollapse.Resolve("Legs", isAllSelection: false, overrides));
    }

    [Fact]
    public void Resolve_NullOverrides_UsesDefault()
    {
        Assert.False(GroupCollapse.Resolve("Chest", isAllSelection: true, null));
        Assert.True(GroupCollapse.Resolve("Chest", isAllSelection: false, null));
    }

    [Fact]
    public void DisplayHeader_AndChevron()
    {
        Assert.Equal("Chest & Triceps (3)", GroupCollapse.DisplayHeader("Chest & Triceps", 3));
        Assert.Equal("\u25BE", GroupCollapse.Chevron(true));
        Assert.Equal("\u25B8", GroupCollapse.Chevron(false));
    }

    [Fact]
    public void Group_Toggle_ChangesVisibleItemsChevronButKeepsAllItems()
    {
        var group = new DayWorkoutGroup(
            "Chest",
            new[] { new DayWorkoutRow(new DayWorkout { Id = 1, Name = "A" }) },
            isExpanded: false);

        Assert.Empty(group.Items);
        Assert.Equal("\u25B8", group.Chevron);
        Assert.Single(group.AllItems);

        group.IsExpanded = true;

        Assert.Single(group.Items);
        Assert.Equal("\u25BE", group.Chevron);
        Assert.Single(group.AllItems);
    }

    [Fact]
    public void DayWorkoutGroups_AllSelection_CollapsedWithCounts_PinnedAlwaysExpanded()
    {
        var items = new[]
        {
            DW(1, "A", "Chest & Triceps"),
            DW(2, "B", "Chest & Triceps"),
            DW(3, "C", "Chest & Triceps"),
            DW(4, "D", "Back"),
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.DayWorkout, 4, "D") };

        var groups = DayWorkoutBrowseQuery.Groups(items, null, pins, isAllSelection: true);

        Assert.Equal("Pinned", groups[0].Header);
        Assert.True(groups[0].IsExpanded);
        Assert.Equal("Pinned (1)", groups[0].DisplayHeader);

        var chest = Assert.Single(groups, g => g.Header == "Chest & Triceps");
        Assert.False(chest.IsExpanded);
        Assert.Equal("Chest & Triceps (3)", chest.DisplayHeader);
        Assert.Empty(chest.Items);
        Assert.Equal(3, chest.AllItems.Count);
    }

    [Fact]
    public void DayWorkoutGroups_SpecificSelection_ExpandedAndHonoursOverride()
    {
        var items = new[] { DW(1, "A", "Chest"), DW(2, "B", "Chest") };

        var group = Assert.Single(DayWorkoutBrowseQuery.GroupsForSelection(items, "Chest", null));
        Assert.True(group.IsExpanded);
        Assert.Equal(2, group.Items.Count);

        var overrides = new Dictionary<string, bool> { ["Chest"] = false };
        var collapsed = Assert.Single(DayWorkoutBrowseQuery.GroupsForSelection(items, "Chest", null, null, overrides));
        Assert.False(collapsed.IsExpanded);
        Assert.Empty(collapsed.Items);
    }

    [Fact]
    public void ProgramGroups_AllSelection_CollapsedWithCounts_PinnedAlwaysExpanded()
    {
        var programs = new[]
        {
            P(1, "A", "Cricket", "Pacer", 3),
            P(2, "B", "Cricket", "Pacer", 3),
            P(3, "C", "Cricket", "Pacer", 3),
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, "B") };

        var groups = ProgramBrowseQuery.Groups(programs, null, pins, isAllSelection: true);

        Assert.Equal("Pinned", groups[0].Header);
        Assert.True(groups[0].IsExpanded);
        Assert.Equal("Pinned (1)", groups[0].DisplayHeader);

        var pacer = Assert.Single(groups, g => g.Header == "Cricket · Pacer");
        Assert.False(pacer.IsExpanded);
        Assert.Equal("Cricket · Pacer (2)", pacer.DisplayHeader);
        Assert.Empty(pacer.Items);
        Assert.Equal(2, pacer.AllItems.Count);
    }

    [Fact]
    public void ProgramGroups_SpecificSelection_ExpandedAndHonoursOverride()
    {
        var programs = new[] { P(1, "A", "Tennis", "All", 2), P(2, "B", "Tennis", "All", 2) };

        var group = Assert.Single(ProgramBrowseQuery.GroupsForSelection(programs, "Tennis", "2", null));
        Assert.True(group.IsExpanded);
        Assert.Equal(2, group.Items.Count);
        Assert.Equal("2 days (2)", group.DisplayHeader);

        var overrides = new Dictionary<string, bool> { ["2 days"] = false };
        var collapsed = Assert.Single(ProgramBrowseQuery.GroupsForSelection(programs, "Tennis", "2", null, null, overrides));
        Assert.False(collapsed.IsExpanded);
        Assert.Empty(collapsed.Items);
    }

    private static DayWorkout DW(int id, string name, string muscleGroup) => new()
    {
        Id = id,
        Name = name,
        Status = "approved",
        MuscleGroup = muscleGroup,
        Blocks = new List<DayWorkoutBlock>()
    };

    private static Program P(int id, string name, string sport, string role, int days) => new()
    {
        Id = id,
        Name = name,
        Sport = sport,
        Role = role,
        Status = "approved",
        Sessions = Enumerable.Range(1, days)
            .Select(i => new ProgramSession { Name = $"D{i}", Entries = new List<ProgramEntry>() })
            .ToList()
    };
}
