using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class DayWorkoutTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void Bundle_ContainsAllApprovedDayWorkouts()
    {
        var root = RepoRoot();
        var bundle = LoadBundle(root);
        var approved = ReadApprovedDayWorkouts(root);

        Assert.Equal(approved.Count, bundle.DayWorkouts.Count);
        Assert.All(bundle.DayWorkouts, d => Assert.Equal("approved", d.Status));
        Assert.Equal(bundle.DayWorkouts.Count, bundle.DayWorkouts.Select(d => d.Id).Distinct().Count());
        Assert.Equal(bundle.DayWorkouts.Count, bundle.DayWorkouts.Select(d => d.Name.Trim().ToLowerInvariant()).Distinct().Count());

        // Each muscle group present in approved data must be present in the bundle.
        var dataGroups = approved.Select(d => d.MuscleGroup).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var bundleGroups = bundle.DayWorkouts.Select(d => d.MuscleGroup).Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        Assert.True(dataGroups.SetEquals(bundleGroups));
    }

    [Fact]
    public void Chips_IncludeCourtAfterFullBody_AndCourtWorkoutsCarrySports()
    {
        var root = RepoRoot();
        var bundle = LoadBundle(root);
        var approvedCourtCount = ReadApprovedDayWorkouts(root).Count(w => w.MuscleGroup == "Court");

        var chips = DayWorkoutBrowseQuery.Chips(bundle.DayWorkouts);
        var keys = chips.Select(c => c.Key).ToArray();
        Assert.Contains("Court", keys);
        Assert.Equal(1, Array.IndexOf(keys, "Court") - Array.IndexOf(keys, "Full Body"));
        Assert.Equal(approvedCourtCount, chips.Single(c => c.Key == "Court").Count);

        var groups = DayWorkoutBrowseQuery.Groups(bundle.DayWorkouts);
        var headers = groups.Select(g => g.Header).ToArray();
        Assert.Equal(1, Array.IndexOf(headers, "Court") - Array.IndexOf(headers, "Full Body"));

        var court = bundle.DayWorkouts.Where(w => w.MuscleGroup == "Court").ToList();
        Assert.Equal(approvedCourtCount, court.Count);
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
        var root = RepoRoot();
        var json = File.ReadAllText(Path.Combine(root, "build", "app-bundle.json"));
        var approvedCount = ReadApprovedDayWorkouts(root).Count;

        // An installed older app has models without sports/sport_notes. System.Text.Json
        // skips unmapped members by default, so the new bundle still deserializes for it.
        var legacy = JsonSerializer.Deserialize<LegacyBundle>(json, JsonOptions)!;
        Assert.Equal(approvedCount, legacy.DayWorkouts.Count);
        Assert.Equal("Court", legacy.DayWorkouts.Single(w => w.Id == 73).MuscleGroup);

        // Likewise, an unknown future field does not break today's model.
        var withUnknown = "{\"day_workouts\":[{\"id\":1,\"name\":\"X\",\"muscle_group\":\"Court\",\"blocks\":[],\"status\":\"approved\",\"future_field\":42}]}";
        var parsed = JsonSerializer.Deserialize<Bundle>(withUnknown, JsonOptions)!;
        Assert.Single(parsed.DayWorkouts);
    }

    private static List<DayWorkout> ReadApprovedDayWorkouts(string root)
    {
        return File.ReadLines(Path.Combine(root, "data", "day_workouts.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => JsonSerializer.Deserialize<DayWorkout>(l, JsonOptions)!)
            .Where(d => d.Status == "approved")
            .ToList();
    }

    private static Bundle LoadBundle(string root)
    {
        var json = File.ReadAllText(Path.Combine(root, "build", "app-bundle.json"));
        return JsonSerializer.Deserialize<Bundle>(json, JsonOptions)!;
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
