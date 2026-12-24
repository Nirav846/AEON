using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class PinQueryTests
{
    [Fact]
    public void DayWorkoutGroups_PinnedGroupFirst_AndExcludedFromMuscleGroups()
    {
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.DayWorkout, 2, "B") };
        var items = new[] {
            new DayWorkout{ Id=1, Name="A", MuscleGroup="Chest", Blocks=new(), Status="approved"},
            new DayWorkout{ Id=2, Name="B", MuscleGroup="Legs", Blocks=new(), Status="approved"},
            new DayWorkout{ Id=3, Name="C", MuscleGroup="Chest", Blocks=new(), Status="approved"},
        };
        var groups = DayWorkoutBrowseQuery.Groups(items, null, pins);
        Assert.Equal("Pinned", groups[0].Header);
        Assert.Single(groups[0].Items);
        Assert.Equal(2, groups[0].Items[0].Workout.Id);
        Assert.True(groups[0].Items[0].IsPinned);
        Assert.DoesNotContain(groups.Skip(1).SelectMany(g=>g.Items), r => r.Workout.Id == 2);
    }

    [Fact]
    public void ProgramGroups_PinnedGroupFirst_AndExcludedFromNormalGroups()
    {
        var p2 = new Program { Id = 2, Name = "Old", Sport = "Bodybuilding", Role = "All", Status = "superseded", Sessions = new(){ new ProgramSession{ Name="D1", Focus="f", Entries=new()} } };
        var p4 = new Program { Id = 4, Name = "New", Sport = "Bodybuilding", Role = "All", Status = "approved", Supersedes = 2, Sessions = new(){ new ProgramSession{ Name="D1", Focus="f", Entries=new()} } };
        var all = new[] { p2, p4 };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Program, 2, "Old") };
        var groups = ProgramBrowseQuery.Groups(new[] { p4 }, null, pins); // only approved shown
        Assert.Equal("Pinned", groups[0].Header);
        Assert.Equal(4, groups[0].Items[0].Program.Id);
        Assert.True(groups[0].Items[0].IsPinned);
    }

    [Fact]
    public void Ideas_PinnedFirst_Stable()
    {
        var complexes = new[] {
            new Complex{ Id=1, Name="A", Sport="Cricket", Role="Batsman", Category="Power", Focus="f", Execution="e", Swap="s", Equipment=new(), Status="approved"},
            new Complex{ Id=2, Name="B", Sport="Cricket", Role="Batsman", Category="Power", Focus="f", Execution="e", Swap="s", Equipment=new(), Status="approved"},
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Complex, 2, "B") };
        var rows = BrowseQuery.Ideas(complexes, "Cricket", "Batsman", "Power", pins, null);
        Assert.Equal(2, rows[0].Complex.Id);
        Assert.True(rows[0].IsPinned);
        Assert.Equal(1, rows[1].Complex.Id);
    }

    [Fact]
    public void ConditioningProtocols_PinnedFirst()
    {
        var protos = new[] {
            new ConditioningProtocol{ Id=1, Name="A", Sport="Cricket", Modality="Run", WorkToRest="1:1", Status="approved"},
            new ConditioningProtocol{ Id=2, Name="B", Sport="Cricket", Modality="Run", WorkToRest="1:1", Status="approved"},
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Conditioning, 2, "B") };
        var rows = ConditioningBrowseQuery.Protocols(protos, "Cricket", "Run", pins);
        Assert.Equal(2, rows[0].Protocol.Id);
        Assert.True(rows[0].IsPinned);
    }
}
