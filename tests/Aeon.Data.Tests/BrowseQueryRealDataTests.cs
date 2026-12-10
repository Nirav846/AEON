using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BrowseQueryRealDataTests
{
    private static Bundle LoadBundle()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "build", "app-bundle.json");
            if (File.Exists(candidate))
            {
                var json = File.ReadAllText(candidate);
                return JsonSerializer.Deserialize<Bundle>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not locate build/app-bundle.json by walking up from test base directory.");
    }

    [Fact]
    public void RealBundle_Invariants()
    {
        var bundle = LoadBundle();
        var complexes = bundle.Complexes;
        Assert.NotEmpty(complexes);

        // sum of primary counts across sports equals bundle complex count
        var sports = BrowseQuery.Sports(complexes);
        Assert.Equal(complexes.Count, sports.Sum(s => s.PrimaryCount));

        // every record appears exactly once under its own (sport, role, category)
        foreach (var c in complexes)
        {
            var ideas = BrowseQuery.Ideas(complexes, c.Sport, c.Role, c.Category);
            Assert.Single(ideas, r => r.Complex.Id == c.Id && !r.IsAlsoSuit);
        }

        // no list contains a duplicate Id
        foreach (var sport in sports)
        {
            foreach (var role in BrowseQuery.Roles(complexes, sport.Name))
            {
                foreach (var cat in BrowseQuery.Categories(complexes, sport.Name, role.Role))
                {
                    var ideas = BrowseQuery.Ideas(complexes, sport.Name, role.Role, cat.Category);
                    Assert.Equal(ideas.Count, ideas.Select(r => r.Complex.Id).Distinct().Count());
                }
            }
        }

        var sportNames = sports.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);

        // every Universal complex appears under every other sport in (S, All) with note "Universal"
        foreach (var c in complexes.Where(x => string.Equals(x.Sport, "Universal", StringComparison.Ordinal)))
        {
            foreach (var s in sportNames.Where(s => !string.Equals(s, "Universal", StringComparison.Ordinal)))
            {
                var ideas = BrowseQuery.Ideas(complexes, s, "All", c.Category);
                var match = ideas.SingleOrDefault(r => r.Complex.Id == c.Id);
                Assert.NotNull(match);
                Assert.True(match!.IsAlsoSuit);
                Assert.Equal("Universal", match.AlsoSuitsNote);
            }
        }

        // every non-Universal record whose also_suits contains S appears in (S, All) with the badge
        foreach (var c in complexes.Where(x => !string.Equals(x.Sport, "Universal", StringComparison.Ordinal)))
        {
            foreach (var s in c.AlsoSuits ?? Enumerable.Empty<string>())
            {
                if (!sportNames.Contains(s)) continue; // only real bundle sports
                var ideas = BrowseQuery.Ideas(complexes, s, "All", c.Category);
                var match = ideas.SingleOrDefault(r => r.Complex.Id == c.Id);
                Assert.NotNull(match);
                Assert.True(match!.IsAlsoSuit);
                Assert.Equal($"Also suits - from {c.Sport}", match.AlsoSuitsNote);
            }
        }

        // every record whose also_suits_roles contains R appears in (own sport, R) with the badge
        foreach (var c in complexes)
        {
            foreach (var r in c.AlsoSuitsRoles ?? Enumerable.Empty<string>())
            {
                var ideas = BrowseQuery.Ideas(complexes, c.Sport, r, c.Category);
                var match = ideas.SingleOrDefault(x => x.Complex.Id == c.Id);
                Assert.NotNull(match);
                Assert.True(match!.IsAlsoSuit);
                Assert.Equal($"Also suits - from {c.Role}", match.AlsoSuitsNote);
            }
        }
    }

    [Fact]
    public void RealBundle_SpecificRole_HasNoCrossSportRows()
    {
        var bundle = LoadBundle();
        var complexes = bundle.Complexes;
        var sports = BrowseQuery.Sports(complexes).Select(s => s.Name).ToList();

        foreach (var sport in sports)
        {
            foreach (var role in BrowseQuery.Roles(complexes, sport).Select(r => r.Role).Where(r => !string.Equals(r, "All", StringComparison.Ordinal)))
            {
                foreach (var category in BrowseQuery.Categories(complexes, sport, role).Select(c => c.Category))
                {
                    foreach (var row in BrowseQuery.Ideas(complexes, sport, role, category))
                    {
                        Assert.False(!string.Equals(row.Complex.Sport, sport, StringComparison.Ordinal),
                            $"Cross-sport row leaked into specific role: sport={sport} role={role} category={category} id={row.Complex.Id} rowSport={row.Complex.Sport}");

                        var isPrimary = string.Equals(row.Complex.Sport, sport, StringComparison.Ordinal)
                            && string.Equals(row.Complex.Role, role, StringComparison.Ordinal);
                        var isAlsoRole = string.Equals(row.Complex.Sport, sport, StringComparison.Ordinal)
                            && row.IsAlsoSuit;
                        Assert.True(isPrimary || isAlsoRole,
                            $"Unexpected row kind in specific role: sport={sport} role={role} category={category} id={row.Complex.Id} rowSport={row.Complex.Sport} rowRole={row.Complex.Role} isAlsoSuit={row.IsAlsoSuit}");
                    }
                }
            }
        }
    }
}
