using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ComplexConventionTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var bundle = Path.Combine(dir.FullName, "build", "app-bundle.json");
            if (File.Exists(bundle))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root containing build/app-bundle.json");
    }

    private static Bundle LoadBundle()
    {
        var path = Path.Combine(RepoRoot, "build", "app-bundle.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<Bundle>(json, JsonOptions)
               ?? throw new InvalidOperationException("Bundle deserialized to null");
    }

    [Fact]
    public void EveryComplex_HasNonEmptyMuscles_AtMost300()
    {
        var bundle = LoadBundle();
        Assert.NotEmpty(bundle.Complexes);
        foreach (var c in bundle.Complexes)
        {
            Assert.True(!string.IsNullOrWhiteSpace(c.Muscles), $"complex {c.Id} {c.Name} missing muscles");
            Assert.True(c.Muscles!.Length <= 300, $"complex {c.Id} {c.Name} muscles too long ({c.Muscles.Length})");
        }
    }

    [Fact]
    public void RedirectOverrides_MatchBundleRedirects()
    {
        var path = Path.Combine(RepoRoot, "data", "redirect_overrides.json");
        Assert.True(File.Exists(path), "data/redirect_overrides.json missing");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var overrides = doc.RootElement.GetProperty("overrides").EnumerateArray().ToList();
        Assert.NotEmpty(overrides);

        var bundle = LoadBundle();
        Assert.NotNull(bundle.ComplexRedirects);
        var redirects = bundle.ComplexRedirects!;
        var complexIds = bundle.Complexes.Select(c => c.Id).ToHashSet();

        foreach (var ov in overrides)
        {
            var from = ov.GetProperty("from").GetInt32();
            var to = ov.GetProperty("to").GetInt32();
            var key = from.ToString();
            Assert.True(redirects.ContainsKey(key), $"override from {from} missing from bundle complex_redirects");
            Assert.Equal(to, redirects[key]);
            Assert.Contains(to, complexIds);
        }
    }
}