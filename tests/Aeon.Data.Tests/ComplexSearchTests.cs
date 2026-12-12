using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ComplexSearchTests
{
    private static Complex C(string name = "n", string focus = "f", string category = "cat", List<string>? goals = null, string? muscles = null,
        string execution = "exec", string swap = "swap", List<string>? equipment = null, string? howTo = null)
        => new()
        {
            Id = 1,
            Name = name,
            Focus = focus,
            Category = category,
            Goals = goals,
            Muscles = muscles,
            Execution = execution,
            Swap = swap,
            Equipment = equipment ?? new List<string> { "Bodyweight" },
            HowToPerform = howTo,
            Sport = "Bodybuilding",
            Role = "All",
            Status = "approved"
        };

    [Fact]
    public void Matches_Each_Field_And_Reports_Label()
    {
        Assert.Equal("name", ComplexSearch.MatchField("press", C(name: "Bench Press")));
        Assert.Equal("focus", ComplexSearch.MatchField("hypertrophy", C(focus: "Chest: Hypertrophy")));
        Assert.Equal("category", ComplexSearch.MatchField("push", C(category: "Push")));
        Assert.Equal("goals", ComplexSearch.MatchField("strength", C(goals: new List<string> { "max-strength" })));
        Assert.Equal("muscles", ComplexSearch.MatchField("quad", C(muscles: "quadriceps, glutes")));
        Assert.Equal("execution", ComplexSearch.MatchField("tempo", C(execution: "3s tempo squat")));
        Assert.Equal("swap", ComplexSearch.MatchField("dumbbell", C(swap: "Dumbbell goblet squat")));
        Assert.Equal("equipment", ComplexSearch.MatchField("barbell", C(equipment: new List<string> { "Barbell" })));
    }

    [Fact]
    public void Precedence_Name_Before_Muscles()
    {
        var c = C(name: "Quadriceps Builder", muscles: "quadriceps, glutes");
        Assert.Equal("name", ComplexSearch.MatchField("quadriceps", c));
    }

    [Fact]
    public void Muscles_Match()
    {
        var c = C(name: "Leg Pair", muscles: "quadriceps, gluteus maximus");
        Assert.Equal("muscles", ComplexSearch.MatchField("quadriceps", c));
    }

    [Fact]
    public void Case_Insensitive()
    {
        Assert.Equal("muscles", ComplexSearch.MatchField("QUADRICEPS", C(muscles: "quadriceps")));
        Assert.Equal("name", ComplexSearch.MatchField("bench", C(name: "BENCH PRESS")));
    }

    [Fact]
    public void Null_Safe()
    {
        var c = new Complex { Id = 1, Name = "X", Focus = "f", Category = "Push", Execution = "e", Swap = "s", Equipment = new List<string>(), Sport = "Bodybuilding", Role = "All", Status = "approved" };
        Assert.Null(ComplexSearch.MatchField("quadriceps", c));
        Assert.Null(ComplexSearch.MatchField("anything", c with { Goals = null, Muscles = null, Equipment = null! }));
    }

    [Fact]
    public void HowToPerform_Not_Searched()
    {
        var c = C(howTo: "Use a slow eccentric and squeeze quadriceps hard");
        Assert.Null(ComplexSearch.MatchField("eccentric", c));
        Assert.Null(ComplexSearch.MatchField("quadriceps", c));
    }

    [Fact]
    public void RealBundle_Quadriceps_Finds_Bodybuilding_And_TimeEfficient_Finds_Goals()
    {
        var bundle = LoadBundle();
        var quad = bundle.Complexes.Where(c => ComplexSearch.MatchField("quadriceps", c) is not null).ToList();
        Assert.Contains(quad, c => c.Sport == "Bodybuilding");

        var time = bundle.Complexes.Where(c => ComplexSearch.MatchField("Time-efficient", c) is not null).ToList();
        Assert.NotEmpty(time);
        Assert.Contains(time, c => ComplexSearch.MatchField("Time-efficient", c) == "goals");
    }

    private static Bundle LoadBundle()
    {
        var path = Path.Combine(RepoRoot(), "build", "app-bundle.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<Bundle>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root not found");
    }
}
