using System.Text;
using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BundleFetcherCacheSeedTests
{
    [Fact]
    public void SeedCacheIfMissingOrOlder_ReplacesOlderCache_ButNotNewerCache()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aeon-cache-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var older = BuildBundle("1.0.0", "2026-01-01T00:00:00+00:00", name:"Old");
            var newer = BuildBundle("1.0.1", "2026-02-01T00:00:00+00:00", name:"New");

            var fetcher = new BundleFetcher(new HttpClient(new ThrowHandler()), dir, "http://127.0.0.1:1");

            // seed missing
            fetcher.SeedCacheIfMissingOrOlder(older.bytes, older.bundle.Version, older.bundle.GeneratedAt);
            var cached1 = JsonSerializer.Deserialize<Bundle>(File.ReadAllBytes(Path.Combine(dir, "app-bundle.json")));
            Assert.Equal("Old", cached1!.Complexes[0].Name);

            // older embedded must NOT replace newer cache
            fetcher.SeedCacheIfMissingOrOlder(older.bytes, older.bundle.Version, older.bundle.GeneratedAt);
            var cached2 = JsonSerializer.Deserialize<Bundle>(File.ReadAllBytes(Path.Combine(dir, "app-bundle.json")));
            Assert.Equal("Old", cached2!.Complexes[0].Name);

            // newer embedded replaces older cache
            fetcher.SeedCacheIfMissingOrOlder(newer.bytes, newer.bundle.Version, newer.bundle.GeneratedAt);
            var cached3 = JsonSerializer.Deserialize<Bundle>(File.ReadAllBytes(Path.Combine(dir, "app-bundle.json")));
            Assert.Equal("New", cached3!.Complexes[0].Name);

            // older again must not roll back
            fetcher.SeedCacheIfMissingOrOlder(older.bytes, older.bundle.Version, older.bundle.GeneratedAt);
            var cached4 = JsonSerializer.Deserialize<Bundle>(File.ReadAllBytes(Path.Combine(dir, "app-bundle.json")));
            Assert.Equal("New", cached4!.Complexes[0].Name);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    private static (Bundle bundle, byte[] bytes) BuildBundle(string versionLabel, string generatedAt, string name)
    {
        var bundle = new Bundle
        {
            Complexes = new List<Complex> { new Complex { Id = 1, Name = name, Sport="Bodybuilding", Role="All", Category="Multi", Focus="f", Execution="e", Swap="s", Equipment=new List<string>{"DB"}, Status="approved" } },
            Circuits = new(),
            Conditioning = new(),
            Concepts = new(),
            Programs = new(),
            DayWorkouts = new(),
            ComplexRedirects = new Dictionary<string,int>(),
            GeneratedAt = DateTimeOffset.Parse(generatedAt)
        };
        // compute version using V3 over content
        var node = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(bundle))!.AsObject();
        node.Remove("version");
        var bytesNoVer = Encoding.UTF8.GetBytes(node.ToJsonString(new JsonSerializerOptions{WriteIndented=false}));
        var ver = BundleHasher.ComputeVersion(bytesNoVer, BundleHasher.PayloadKeysV3);
        node["version"] = ver;
        var bytes = Encoding.UTF8.GetBytes(node.ToJsonString(new JsonSerializerOptions{WriteIndented=false}));
        var final = JsonSerializer.Deserialize<Bundle>(bytes)!;
        return (final, bytes);
    }

    private sealed class ThrowHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("no network");
    }
}
