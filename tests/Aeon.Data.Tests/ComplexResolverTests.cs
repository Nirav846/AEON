using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ComplexResolverTests
{
    private static readonly List<Complex> Complexes = new()
    {
        new Complex { Id = 246, Name = "New A", Sport = "Cricket", Role = "Batsman", Category = "Push", Focus = "f", Execution = "e", Swap = "s", Equipment = new List<string>{"Bodyweight"}, Status = "approved" },
        new Complex { Id = 247, Name = "New B", Sport = "Cricket", Role = "Batsman", Category = "Push", Focus = "f", Execution = "e", Swap = "s", Equipment = new List<string>{"Bodyweight"}, Status = "approved" },
    };

    [Fact]
    public void Direct_Hit()
    {
        var (c, redirected) = ComplexResolver.Resolve(Complexes, null, 246);
        Assert.NotNull(c);
        Assert.Equal(246, c!.Id);
        Assert.False(redirected);
    }

    [Fact]
    public void OneHop_Redirect()
    {
        var redirects = new Dictionary<string, int> { ["174"] = 246 };
        var (c, redirected) = ComplexResolver.Resolve(Complexes, redirects, 174);
        Assert.NotNull(c);
        Assert.Equal(246, c!.Id);
        Assert.True(redirected);
    }

    [Fact]
    public void MultiHop_Chain_Collapsed_In_Table()
    {
        var redirects = new Dictionary<string, int> { ["67"] = 246, ["174"] = 246 };
        var (c, redirected) = ComplexResolver.Resolve(Complexes, redirects, 67);
        Assert.NotNull(c);
        Assert.Equal(246, c!.Id);
        Assert.True(redirected);
    }

    [Fact]
    public void Unknown_Id()
    {
        var (c, redirected) = ComplexResolver.Resolve(Complexes, new Dictionary<string, int> { ["174"] = 246 }, 999);
        Assert.Null(c);
        Assert.False(redirected);
    }

    [Fact]
    public void Null_Table()
    {
        var (c, redirected) = ComplexResolver.Resolve(Complexes, null, 174);
        Assert.Null(c);
        Assert.False(redirected);
    }

    [Fact]
    public void Redirect_Target_Missing_Returns_Null()
    {
        var redirects = new Dictionary<string, int> { ["174"] = 999 };
        var (c, redirected) = ComplexResolver.Resolve(Complexes, redirects, 174);
        Assert.Null(c);
        Assert.False(redirected);
    }

    [Fact]
    public void Direct_Hit_Wins_Over_Redirect()
    {
        var complexes = new List<Complex>(Complexes) { new Complex { Id = 174, Name = "Live", Sport="Cricket", Role="Batsman", Category="Push", Focus="f", Execution="e", Swap="s", Equipment=new List<string>{"Bodyweight"}, Status="approved" } };
        var redirects = new Dictionary<string, int> { ["174"] = 246 };
        var (c, redirected) = ComplexResolver.Resolve(complexes, redirects, 174);
        Assert.NotNull(c);
        Assert.Equal(174, c!.Id);
        Assert.False(redirected);
    }

    [Fact]
    public void RealBundle_Redirects_Are_Valid_And_Examples_Exist()
    {
        var bundle = LoadBundle();
        Assert.NotNull(bundle.ComplexRedirects);
        var redirects = bundle.ComplexRedirects!;
        var byId = bundle.Complexes.ToDictionary(c => c.Id);
        foreach (var kv in redirects)
        {
            Assert.True(int.TryParse(kv.Key, out var oldId));
            Assert.False(byId.ContainsKey(oldId), $"redirect key {oldId} should not be a live complex");
            Assert.True(byId.ContainsKey(kv.Value), $"redirect target {kv.Value} missing");
            Assert.Equal("approved", byId[kv.Value].Status);
        }
        Assert.Equal(246, redirects["174"]);
        Assert.Equal(247, redirects["170"]);
        if (redirects.ContainsKey("67"))
            Assert.Equal(246, redirects["67"]);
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
