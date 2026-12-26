using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

/// <summary>
/// Programs are hand-written templates: a repeating week of sessions whose entries
/// point at approved complexes or conditioning protocols. Nothing prescribes sets or
/// reps except each entry's free-text rx, so these tests check shape, resolution and
/// sport coherence - never a prescription.
/// </summary>
public class ProgramTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void Program_DeserializesSessionsEntriesAndOptionalFields()
    {
        const string json = """
            {
              "id": 7,
              "supersedes": 6,
              "name": "Test Program",
              "sport": "Bodybuilding",
              "role": "All",
              "goals": ["Beginner-friendly"],
              "summary": "A short description long enough to satisfy the schema minimum.",
              "progression": "Add a rep per week.",
              "sessions": [
                {
                  "name": "Day A",
                  "focus": "Full body",
                  "entries": [
                    { "ref": "complex", "id": 261, "rx": "3 x 8", "note": "Control the descent." },
                    { "ref": "conditioning", "id": 55, "rx": "10 min easy" }
                  ]
                }
              ],
              "status": "approved"
            }
            """;

        var program = JsonSerializer.Deserialize<Program>(json, JsonOptions);

        Assert.NotNull(program);
        Assert.Equal(7, program!.Id);
        Assert.Equal(6, program.Supersedes);
        Assert.Equal("Add a rep per week.", program.Progression);
        var session = Assert.Single(program.Sessions);
        Assert.Equal("Day A", session.Name);
        Assert.Equal(2, session.Entries.Count);
        Assert.Equal("complex", session.Entries[0].Kind);
        Assert.Equal(261, session.Entries[0].Id);
        Assert.Equal("3 x 8", session.Entries[0].Rx);
        Assert.Equal("Control the descent.", session.Entries[0].Note);
        Assert.Null(session.Entries[1].Note);
    }

    [Fact]
    public void Program_DeserializesWithoutSupersedesAndProgression_AsNull()
    {
        const string json = """
            {
              "id": 1,
              "name": "Test Program",
              "sport": "Bodybuilding",
              "role": "All",
              "goals": ["Beginner-friendly"],
              "summary": "A short description long enough to satisfy the schema minimum.",
              "sessions": [],
              "status": "approved"
            }
            """;

        var program = JsonSerializer.Deserialize<Program>(json, JsonOptions);

        Assert.NotNull(program);
        Assert.Null(program!.Supersedes);
        Assert.Null(program.Progression);
    }

    [Fact]
    public void Bundle_WithoutProgramsKey_YieldsEmptyListNotEmptyNull()
    {
        // A bundle written before programs existed omits the key entirely. Callers must
        // see an empty list, never null, or every iteration over Programs would throw.
        const string json = """
            {
              "complexes": [],
              "circuits": [],
              "conditioning": [],
              "concepts": [],
              "version": "0000000000000000",
              "generated_at": "2026-01-01T00:00:00+00:00"
            }
            """;

        var bundle = JsonSerializer.Deserialize<Bundle>(json, JsonOptions);

        Assert.NotNull(bundle);
        Assert.NotNull(bundle!.Programs);
        Assert.Empty(bundle.Programs);
    }

    [Fact]
    public void RealBundle_Programs_ObeyStructuralInvariants()
    {
        var bundle = LoadBundle();
        Assert.NotEmpty(bundle.Programs);

        var ids = new HashSet<int>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var program in bundle.Programs)
        {
            Assert.True(program.Id > 0, "program id must be positive");
            Assert.True(ids.Add(program.Id), $"duplicate program id {program.Id}");
            Assert.False(string.IsNullOrWhiteSpace(program.Name));
            Assert.True(names.Add($"{program.Sport}|{program.Name}"),
                $"duplicate program name '{program.Name}' for {program.Sport}");
            Assert.Equal("approved", program.Status);
            Assert.False(string.IsNullOrWhiteSpace(program.Summary));
            Assert.InRange(program.Goals.Count, 1, 3);
            Assert.InRange(program.Sessions.Count, 1, 7);
            Assert.Contains(program.Goals, g => !string.IsNullOrWhiteSpace(g));

            var sessionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var session in program.Sessions)
            {
                Assert.InRange(session.Name.Length, 2, 40);
                Assert.InRange(session.Focus.Length, 2, 80);
                Assert.True(sessionNames.Add(session.Name),
                    $"program {program.Id} repeats session name '{session.Name}'");
                Assert.InRange(session.Entries.Count, 2, 12);

                var refs = new HashSet<(string, int)>();
                foreach (var entry in session.Entries)
                {
                    Assert.Contains(entry.Kind, new[] { "complex", "conditioning", "exercise" });
                    Assert.InRange(entry.Rx.Length, 3, 160);
                    Assert.Equal(entry.Rx, entry.Rx.Trim());
                    Assert.False(string.IsNullOrWhiteSpace(entry.Rx));
                    if (entry.Note is not null)
                    {
                        Assert.InRange(entry.Note.Length, 1, 200);
                        Assert.Equal(entry.Note, entry.Note.Trim());
                    }
                    if (entry.Kind != "exercise")
                    {
                        var id = entry.Id ?? -1;
                        Assert.True(refs.Add((entry.Kind, id)),
                            $"program {program.Id} session '{session.Name}' repeats " +
                            $"{entry.Kind} id {entry.Id}");
                    }
                }
            }
        }
    }

    [Fact]
    public void RealBundle_ProgramEntries_ResolveToApprovedRecordsThatSuitTheSport()
    {
        var bundle = LoadBundle();
        var complexes = bundle.Complexes.ToDictionary(c => c.Id);
        var conditioning = bundle.Conditioning.ToDictionary(c => c.Id);

        foreach (var program in bundle.Programs)
        {
            foreach (var session in program.Sessions)
            {
                foreach (var entry in session.Entries)
                {
                    if (entry.Kind == "complex")
                    {
                        var id = entry.Id ?? -1;
                        Assert.True(complexes.TryGetValue(id, out var c),
                            $"program {program.Id} references complex id {entry.Id} not in the bundle");
                        Assert.Equal("approved", c!.Status);
                        Assert.True(Suits(c.Sport, c.AlsoSuits, program.Sport),
                            $"complex id {entry.Id} is a {c.Sport} record and does not suit {program.Sport}");
                    }
                    else if (entry.Kind == "conditioning")
                    {
                        var id = entry.Id ?? -1;
                        Assert.True(conditioning.TryGetValue(id, out var c),
                            $"program {program.Id} references conditioning id {entry.Id} not in the bundle");
                        Assert.Equal("approved", c!.Status);
                        Assert.True(Suits(c.Sport, c.AlsoSuits, program.Sport),
                            $"conditioning id {entry.Id} is a {c.Sport} record and does not suit {program.Sport}");
                    }
                    else
                    {
                        Assert.Equal("exercise", entry.Kind);
                        Assert.False(string.IsNullOrWhiteSpace(entry.Name));
                    }
                }
            }
        }
    }

    [Fact]
    public void RealBundle_ProgramGoals_AreInTheirSportVocabulary()
    {
        // goals is a controlled vocabulary wherever schema/goals.vocabulary.json has an
        // entry for the sport. The validator enforces it; this asserts the bundle does too.
        var root = RepoRoot();
        var vocabPath = Path.Combine(root, "schema", "goals.vocabulary.json");
        using var vocabDoc = JsonDocument.Parse(File.ReadAllBytes(vocabPath));

        var bundle = LoadBundle();
        foreach (var program in bundle.Programs)
        {
            if (!vocabDoc.RootElement.TryGetProperty(program.Sport, out var allowed))
            {
                continue;
            }
            var terms = allowed.EnumerateArray().Select(e => e.GetString()).ToHashSet();
            foreach (var goal in program.Goals)
            {
                Assert.Contains(goal, terms);
            }
        }
    }

    [Fact]
    public void RealBundle_ContainsApprovedProgramsMatchingData()
    {
        var root = RepoRoot();
        var bundle = LoadBundle();
        var approved = ReadApprovedPrograms(root);

        Assert.Equal(approved.Count, bundle.Programs.Count);

        var bundleKeys = bundle.Programs.Select(p => $"{p.Sport}|{p.Role}|{p.Name}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dataKeys = approved.Select(p => $"{p.Sport}|{p.Role}|{p.Name}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(dataKeys.SetEquals(bundleKeys));

        // Every sport/role that has approved data is present in the bundle.
        var dataGroups = approved.Select(p => $"{p.Sport}|{p.Role}").Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bundleGroups = bundle.Programs.Select(p => $"{p.Sport}|{p.Role}").Distinct().ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(dataGroups.SetEquals(bundleGroups));

        // Ids and names are unique within the bundle.
        Assert.Equal(bundle.Programs.Count, bundle.Programs.Select(p => p.Id).Distinct().Count());
        Assert.Equal(bundle.Programs.Count, bundle.Programs.Select(p => $"{p.Sport}|{p.Name}".ToLowerInvariant()).Distinct().Count());

        // Known anchors that must remain present (catches accidental drops/renames).
        var split = Assert.Single(bundle.Programs, p => p.Name == "Bodybuilding 5-Day Muscle-Group Split");
        var upperLower = Assert.Single(bundle.Programs, p => p.Name == "Bodybuilding 4-Day Upper/Lower Hypertrophy");
        Assert.Equal(5, split.Sessions.Count);
        Assert.Equal(4, upperLower.Sessions.Count);

        foreach (var session in split.Sessions.Concat(upperLower.Sessions))
        {
            Assert.InRange(session.Entries.Count, 6, 8);
            var last = session.Entries[^1];
            Assert.Contains(last.Kind, new[] { "conditioning", "complex" });
        }

        // Specific intended endings for the anchor programs.
        Assert.Equal("conditioning", split.Sessions.Single(s => s.Name == "Chest: Ramp, Stretch and Pump").Entries[^1].Kind);
        Assert.Equal("conditioning", split.Sessions.Single(s => s.Name == "Back: Width, Thickness and Stretch").Entries[^1].Kind);
        Assert.Equal("complex", split.Sessions.Single(s => s.Name == "Legs: Quad Ramp and Hamstring Stretch").Entries[^1].Kind);
        Assert.Equal("conditioning", split.Sessions.Single(s => s.Name == "Shoulders and Traps: Caps and Roundness").Entries[^1].Kind);
        Assert.Equal("complex", split.Sessions.Single(s => s.Name == "Arms and Abs: Stretch and Squeeze").Entries[^1].Kind);

        Assert.Equal("conditioning", upperLower.Sessions.Single(s => s.Name == "Upper A: Heavy").Entries[^1].Kind);
        Assert.Equal("complex", upperLower.Sessions.Single(s => s.Name == "Lower A: Heavy").Entries[^1].Kind);
        Assert.Equal("conditioning", upperLower.Sessions.Single(s => s.Name == "Upper B: Pump").Entries[^1].Kind);
        Assert.Equal("complex", upperLower.Sessions.Single(s => s.Name == "Lower B: Pump").Entries[^1].Kind);
    }

    /// <summary>
    /// The shared also-suits rule. A program reference is coherent when the record is
    /// from the same sport, is Universal, or lists the program's sport in also_suits.
    /// </summary>
    private static bool Suits(string homeSport, IReadOnlyCollection<string>? alsoSuits, string targetSport)
        => string.Equals(homeSport, targetSport, StringComparison.Ordinal)
           || AlsoSuitsRule.AppliesTo(homeSport, alsoSuits, targetSport);

    private static List<Program> ReadApprovedPrograms(string root)
    {
        return File.ReadLines(Path.Combine(root, "data", "programs.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => JsonSerializer.Deserialize<Program>(l, JsonOptions)!)
            .Where(p => p.Status == "approved")
            .ToList();
    }

    private static Bundle LoadBundle()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        return JsonSerializer.Deserialize<Bundle>(json, JsonOptions)!;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException(
            "Could not locate repo root (AGENTS.md + src/) from test base directory.");
    }
}
