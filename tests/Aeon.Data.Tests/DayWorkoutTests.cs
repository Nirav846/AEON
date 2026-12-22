using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class DayWorkoutTests
{
    [Fact]
    public void Bundle_Contains72ApprovedDayWorkouts()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var bundle = System.Text.Json.JsonSerializer.Deserialize<Bundle>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(72, bundle.DayWorkouts.Count);
        Assert.All(bundle.DayWorkouts, d => Assert.Equal("approved", d.Status));
        Assert.Equal(72, bundle.DayWorkouts.Select(d => d.Id).Distinct().Count());
        Assert.Equal(72, bundle.DayWorkouts.Select(d => d.Name.Trim().ToLowerInvariant()).Distinct().Count());
    }

    [Fact]
    public void Groups_ByMuscleGroup_AndSorts()
    {
        var items = new[] {
            new DayWorkout{ Id=1, Name="B", MuscleGroup="Legs", Blocks=new(), Status="approved"},
            new DayWorkout{ Id=2, Name="A", MuscleGroup="Legs", Blocks=new(), Status="approved"},
            new DayWorkout{ Id=3, Name="C", MuscleGroup="Chest", Blocks=new(), Status="approved"},
        };
        var groups = DayWorkoutBrowseQuery.Groups(items);
        Assert.Equal(new[]{"Chest","Legs"}, groups.Select(g=>g.Header).ToArray());
        Assert.Equal(new[]{"A","B"}, groups.Single(g=>g.Header=="Legs").AllItems.Select(i=>i.Name).ToArray());
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException();
    }
}
