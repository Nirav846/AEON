using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public sealed class ProgramLogicTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void Groups_OrdersAndLabels()
    {
        var programs = new[]
        {
            P(1, "B Program", "Tennis", "All", 2, ["Mass", "Power"]),
            P(2, "A Program", "Cricket", "Batsman", 1, ["Beginner-friendly"]),
            P(3, "C Program", "Cricket", "All", 1, ["Mass"]),
            P(4, "D Program", "Cricket", "Batsman", 1, ["Mass"]),
        };

        var groups = ProgramBrowseQuery.Groups(programs);

        Assert.Equal(["Cricket", "Cricket · Batsman", "Tennis"], groups.Select(g => g.Header).ToArray());
        // Cricket role All first, then Batsman group ordered by session count then name
        var batsman = groups.Single(g => g.Header == "Cricket · Batsman").AllItems;
        Assert.Equal(["A Program", "D Program"], batsman.Select(r => r.Program.Name).ToArray()); // 1 day then 1 day name ordinal
        Assert.Equal("1 day", batsman[0].DaysLabel);
        Assert.Equal("Beginner-friendly", batsman[0].GoalsLabel);

        var tennis = groups.Single(g => g.Header == "Tennis").AllItems.Single();
        Assert.Equal("2 days a week", tennis.DaysLabel);
        Assert.Equal("Mass · Power", tennis.GoalsLabel);
        Assert.Equal(2, tennis.EntryCount);
    }

    [Fact]
    public void Groups_NullAndEmptySafe()
    {
        Assert.Empty(ProgramBrowseQuery.Groups(null));
        Assert.Empty(ProgramBrowseQuery.Groups(Array.Empty<Program>()));
    }

    [Fact]
    public void Resolve_Complex_Redirected_AndMissing()
    {
        var bundle = new Bundle
        {
            Complexes =
            [
                new Complex { Id = 246, Name = "New A", Sport = "Cricket", Role = "Batsman", Category = "Push" }
            ],
            ComplexRedirects = new Dictionary<string, int> { ["174"] = 246 }
        };

        var redirected = ProgramEntryResolver.Resolve(bundle, new ProgramEntry { Kind = "complex", Id = 174, Rx = "3x5" });
        Assert.True(redirected.Found);
        Assert.True(redirected.Redirected);
        Assert.Equal("New A", redirected.Name);
        Assert.Equal("Cricket · Batsman · Push", redirected.Meta);
        Assert.NotNull(redirected.Complex);

        var missing = ProgramEntryResolver.Resolve(bundle, new ProgramEntry { Kind = "complex", Id = 999, Rx = "3x5" });
        Assert.False(missing.Found);
        Assert.False(missing.Redirected);
        Assert.Equal("Unavailable", missing.Name);
        Assert.Equal("not in the current bundle", missing.Meta);
        Assert.Null(missing.Complex);
    }

    [Fact]
    public void Resolve_Conditioning_AndMissing()
    {
        var bundle = new Bundle
        {
            Conditioning =
            [
                new ConditioningProtocol { Id = 55, Name = "Easy Walk", Sport = "Bodybuilding", Modality = "Treadmill", WorkToRest = "Continuous" }
            ]
        };

        var found = ProgramEntryResolver.Resolve(bundle, new ProgramEntry { Kind = "conditioning", Id = 55, Rx = "10 min", Note = "easy" });
        Assert.True(found.Found);
        Assert.False(found.Redirected);
        Assert.Equal("Easy Walk", found.Name);
        Assert.Equal("Bodybuilding · Treadmill · Continuous", found.Meta);
        Assert.NotNull(found.Protocol);

        var missing = ProgramEntryResolver.Resolve(bundle, new ProgramEntry { Kind = "conditioning", Id = 999, Rx = "10 min" });
        Assert.False(missing.Found);
        Assert.Equal("Unavailable", missing.Name);
    }

    [Fact]
    public void CopyPlan_ForSession_Names_RxNote_AndSkip()
    {
        var program = new Program
        {
            Id = 1,
            Name = "My Plan",
            Sport = "Bodybuilding",
            Role = "All",
            Sessions =
            [
                new ProgramSession
                {
                    Name = "Day A",
                    Focus = "Upper",
                    Entries =
                    [
                        new ProgramEntry { Kind = "complex", Id = 1, Rx = "3x8", Note = "slow" },
                        new ProgramEntry { Kind = "complex", Id = 999, Rx = "2x5" }, // missing
                        new ProgramEntry { Kind = "conditioning", Id = 55, Rx = "10 min" }
                    ]
                }
            ]
        };
        var bundle = new Bundle
        {
            Complexes = [new Complex { Id = 1, Name = "Press", Sport = "Bodybuilding", Role = "All", Category = "Push" }],
            Conditioning = [new ConditioningProtocol { Id = 55, Name = "Walk", Sport = "Bodybuilding", Modality = "Treadmill", WorkToRest = "Continuous" }]
        };

        var result = ProgramCopyPlan.ForSession(program, 0, bundle, ["My Plan - Day A"]);
        var workout = Assert.Single(result.Workouts);
        Assert.Equal("My Plan - Day A (2)", workout.Name);
        Assert.Equal("From program: My Plan. Upper", workout.Meta);
        Assert.Equal(2, workout.Entries.Count);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal("3x8 - slow", workout.Entries[0].Rx);
        Assert.Equal("Press", workout.Entries[0].NameSnapshot);
        Assert.Equal("complex", workout.Entries[0].Kind);
        Assert.Equal(1, workout.Entries[0].RefId);
        Assert.Equal("10 min", workout.Entries[1].Rx);
    }

    [Fact]
    public void CopyPlan_ForProgram_DuplicateNumberingAcrossPlan_AndWholeProgram()
    {
        var program = new Program
        {
            Id = 1,
            Name = "Plan",
            Sport = "Bodybuilding",
            Role = "All",
            Sessions =
            [
                new ProgramSession { Name = "A", Focus = "f1", Entries = [new ProgramEntry { Kind = "complex", Id = 1, Rx = "1" }] },
                new ProgramSession { Name = "B", Focus = "f2", Entries = [new ProgramEntry { Kind = "complex", Id = 1, Rx = "2" }] }
            ]
        };
        var bundle = new Bundle { Complexes = [new Complex { Id = 1, Name = "Press", Sport = "Bodybuilding", Role = "All", Category = "Push" }] };

        var result = ProgramCopyPlan.ForProgram(program, bundle, ["Plan - A", "Plan - B", "Plan - B (2)"]);
        Assert.Equal(2, result.Workouts.Count);
        Assert.Equal("Plan - A (2)", result.Workouts[0].Name);
        Assert.Equal("Plan - B (3)", result.Workouts[1].Name); // includes name created earlier in same plan
        Assert.Equal(0, result.SkippedCount);
    }

    [Fact]
    public void RealBundle_ProgramEntriesResolve_AndCopyPlansValid()
    {
        var bundle = LoadBundle();
        Assert.NotEmpty(bundle.Programs);

        var groups = ProgramBrowseQuery.Groups(bundle.Programs);
        Assert.Contains(groups, g => g.Header == "Bodybuilding");

        foreach (var program in bundle.Programs)
        {
            foreach (var session in program.Sessions)
            {
                foreach (var entry in session.Entries)
                {
                    var resolved = ProgramEntryResolver.Resolve(bundle, entry);
                    Assert.True(resolved.Found, $"unresolved {program.Name}/{session.Name} {entry.Kind}:{entry.Id}");
                    Assert.False(resolved.Redirected, $"redirected {program.Name}/{session.Name} {entry.Kind}:{entry.Id}");
                    Assert.False(string.IsNullOrWhiteSpace(resolved.Rx));
                }
            }

            var result = ProgramCopyPlan.ForProgram(program, bundle, Array.Empty<string>());
            Assert.Equal(program.Sessions.Count, result.Workouts.Count);
            Assert.Equal(0, result.SkippedCount);
            Assert.Equal(program.Sessions.Sum(s => s.Entries.Count), result.Workouts.Sum(w => w.Entries.Count));
            Assert.All(result.Workouts, w => Assert.All(w.Entries, e => Assert.False(string.IsNullOrWhiteSpace(e.Rx))));
            Assert.Equal(result.Workouts.Count, result.Workouts.Select(w => w.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    private static Program P(int id, string name, string sport, string role, int sessionCount, List<string> goals)
        => new()
        {
            Id = id,
            Name = name,
            Sport = sport,
            Role = role,
            Goals = goals,
            Sessions = Enumerable.Range(1, sessionCount)
                .Select(i => new ProgramSession { Name = "D" + i, Focus = "F", Entries = [new ProgramEntry { Kind = "complex", Id = 1, Rx = "1" }] })
                .ToList()
        };

    private static Bundle LoadBundle()
    {
        var path = Path.Combine(RepoRoot(), "build", "app-bundle.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<Bundle>(json, JsonOptions)!;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AGENTS.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root not found");
    }
}
