using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BodybuildingConventionTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var bundle = Path.Combine(dir.FullName, "build", "app-bundle.json");
            var vocab = Path.Combine(dir.FullName, "schema", "goals.vocabulary.json");
            if (File.Exists(bundle) && File.Exists(vocab))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root containing build/app-bundle.json and schema/goals.vocabulary.json");
    }

    private static List<Complex> LoadBodybuildingComplexes()
    {
        var path = Path.Combine(RepoRoot, "build", "app-bundle.json");
        var json = File.ReadAllText(path);
        var bundle = JsonSerializer.Deserialize<Bundle>(json, JsonOptions)
                     ?? throw new InvalidOperationException("Bundle deserialized to null");
        return bundle.Complexes.Where(c => c.Sport == "Bodybuilding").ToList();
    }

    private static HashSet<string> LoadBodybuildingGoalVocabulary()
    {
        var path = Path.Combine(RepoRoot, "schema", "goals.vocabulary.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var arr = doc.RootElement.GetProperty("Bodybuilding");
        return arr.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void BodybuildingRecords_Exist()
    {
        var rows = LoadBodybuildingComplexes();
        Assert.NotEmpty(rows);
    }

    [Fact]
    public void NameAndFocus_DoNotContainIsoAbbreviation()
    {
        var rows = LoadBodybuildingComplexes();
        foreach (var c in rows)
        {
            Assert.DoesNotMatch(@"\biso\b", c.Name.ToLowerInvariant());
            Assert.DoesNotMatch(@"\biso\b", c.Focus.ToLowerInvariant());
            Assert.DoesNotContain("(iso)", c.Name.ToLowerInvariant());
            Assert.DoesNotContain("(iso)", c.Focus.ToLowerInvariant());
        }
    }

    [Fact]
    public void Focus_MatchesMuscleColonTechniqueFormat()
    {
        var rows = LoadBodybuildingComplexes();
        foreach (var c in rows)
        {
            var idx = c.Focus.IndexOf(": ", StringComparison.Ordinal);
            Assert.True(idx > 0, $"Id {c.Id} '{c.Name}' focus missing ': ' separator: {c.Focus}");
            Assert.True(idx + 2 < c.Focus.Length, $"Id {c.Id} '{c.Name}' focus missing text after ': ': {c.Focus}");
        }
    }

    [Fact]
    public void Role_IsAll()
    {
        var rows = LoadBodybuildingComplexes();
        foreach (var c in rows)
            Assert.Equal("All", c.Role);
    }

    [Fact]
    public void Goals_AreOneToThreeAndInVocabulary()
    {
        var rows = LoadBodybuildingComplexes();
        var vocab = LoadBodybuildingGoalVocabulary();
        foreach (var c in rows)
        {
            Assert.NotNull(c.Goals);
            Assert.InRange(c.Goals!.Count, 1, 3);
            foreach (var g in c.Goals)
            {
                Assert.Contains(g, vocab);
            }
        }
    }

    [Fact]
    public void Names_AreUniqueWithinBodybuilding()
    {
        var rows = LoadBodybuildingComplexes();
        var dupes = rows.GroupBy(c => c.Name, StringComparer.Ordinal)
                        .Where(g => g.Count() > 1)
                        .Select(g => g.Key)
                        .ToList();
        Assert.Empty(dupes);
    }

    [Fact]
    public void Muscles_AreNonEmpty_AndUnder300Chars()
    {
        var rows = LoadBodybuildingComplexes();
        foreach (var c in rows)
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Muscles), $"{c.Name} must have muscles");
            Assert.True(c.Muscles!.Length <= 300, $"{c.Name} muscles too long ({c.Muscles.Length})");
        }
    }
}
