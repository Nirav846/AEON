using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class DayWorkoutTests
{
    [Fact]
    public void Bundle_Contains84ApprovedDayWorkouts()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var bundle = System.Text.Json.JsonSerializer.Deserialize<Bundle>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(84, bundle.DayWorkouts.Count);
        Assert.All(bundle.DayWorkouts, d => Assert.Equal("approved", d.Status));
        Assert.Equal(84, bundle.DayWorkouts.Select(d => d.Id).Distinct().Count());
        Assert.Equal(84, bundle.DayWorkouts.Select(d => d.Name.Trim().ToLowerInvariant()).Distinct().Count());
    }

    [Fact]
    public void Chips_IncludeCourtAfterFullBody_AndCourtWorkoutsCarrySports()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var bundle = System.Text.Json.JsonSerializer.Deserialize<Bundle>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var chips = DayWorkoutBrowseQuery.Chips(bundle.DayWorkouts);
        var keys = chips.Select(c => c.Key).ToArray();
        Assert.Contains("Court", keys);
        Assert.Equal(1, Array.IndexOf(keys, "Court") - Array.IndexOf(keys, "Full Body"));
        Assert.Equal(6, chips.Single(c => c.Key == "Court").Count);

        var groups = DayWorkoutBrowseQuery.Groups(bundle.DayWorkouts);
        var headers = groups.Select(g => g.Header).ToArray();
        Assert.Equal(1, Array.IndexOf(headers, "Court") - Array.IndexOf(headers, "Full Body"));

        var court = bundle.DayWorkouts.Where(w => w.MuscleGroup == "Court").ToList();
        Assert.Equal(6, court.Count);
        Assert.All(court, w => Assert.Equal(3, w.Sports.Count));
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

    [Fact]
    public void BundleLoading_IgnoresUnknownDayWorkoutFields()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var opts = new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // An installed older app has models without sports/sport_notes. System.Text.Json
        // skips unmapped members by default, so the new bundle still deserializes for it.
        var legacy = System.Text.Json.JsonSerializer.Deserialize<LegacyBundle>(json, opts)!;
        Assert.Equal(84, legacy.DayWorkouts.Count);
        Assert.Equal("Court", legacy.DayWorkouts.Single(w => w.Id == 73).MuscleGroup);

        // Likewise, an unknown future field does not break today's model.
        var withUnknown = "{\"day_workouts\":[{\"id\":1,\"name\":\"X\",\"muscle_group\":\"Court\",\"blocks\":[],\"status\":\"approved\",\"future_field\":42}]}";
        var parsed = System.Text.Json.JsonSerializer.Deserialize<Bundle>(withUnknown, opts)!;
        Assert.Single(parsed.DayWorkouts);
    }

    private sealed record LegacyBundle
    {
        [System.Text.Json.Serialization.JsonPropertyName("day_workouts")]
        public List<LegacyDayWorkout> DayWorkouts { get; init; } = new();
    }

    private sealed record LegacyDayWorkout
    {
        [System.Text.Json.Serialization.JsonPropertyName("id")] public int Id { get; init; }
        [System.Text.Json.Serialization.JsonPropertyName("name")] public string Name { get; init; } = "";
        [System.Text.Json.Serialization.JsonPropertyName("muscle_group")] public string MuscleGroup { get; init; } = "";
        [System.Text.Json.Serialization.JsonPropertyName("status")] public string Status { get; init; } = "";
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
