using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ConditioningBrowseRealDataTests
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
    public void RealBundle_ConditioningBrowse_Invariants()
    {
        var bundle = LoadBundle();
        var all = bundle.Conditioning;
        Assert.NotEmpty(all);

        var sports = ConditioningBrowseQuery.Sports(all);

        // Sum of primary counts equals total conditioning count.
        Assert.Equal(all.Count, sports.Sum(s => s.PrimaryCount));

        // Every protocol appears once under its own (sport, modality).
        foreach (var p in all)
        {
            var items = ConditioningBrowseQuery.Protocols(all, p.Sport, p.Modality);
            Assert.Single(items, x => x.Protocol.Id == p.Id && !x.IsAlsoSuit);
        }

        // No list has duplicate Id.
        foreach (var sport in sports)
        {
            foreach (var mod in ConditioningBrowseQuery.Modalities(all, sport.Name))
            {
                var items = ConditioningBrowseQuery.Protocols(all, sport.Name, mod.Modality);
                Assert.Equal(items.Count, items.Select(x => x.Protocol.Id).Distinct().Count());
            }
        }

        // Every Universal protocol appears under every other sport with the "Universal" badge.
        var sportNames = sports.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var p in all.Where(x => string.Equals(x.Sport, "Universal", StringComparison.Ordinal)))
        {
            foreach (var sport in sportNames.Where(s => !string.Equals(s, "Universal", StringComparison.Ordinal)))
            {
                var items = ConditioningBrowseQuery.Protocols(all, sport, p.Modality);
                var match = Assert.Single(items, x => x.Protocol.Id == p.Id);
                Assert.True(match.IsAlsoSuit);
                Assert.Equal("Universal", match.AlsoSuitsNote);
            }
        }

        // Every also_suits entry appears under its target sport with the right badge.
        foreach (var p in all)
        {
            foreach (var target in p.AlsoSuits ?? Enumerable.Empty<string>())
            {
                Assert.True(sportNames.Contains(target), $"also_suits target '{target}' for {p.Id} is not a known sport");
                var items = ConditioningBrowseQuery.Protocols(all, target, p.Modality);
                var match = Assert.Single(items, x => x.Protocol.Id == p.Id);
                Assert.True(match.IsAlsoSuit);
                Assert.Equal($"Also suits - from {p.Sport}", match.AlsoSuitsNote);
            }
        }
    }
}
