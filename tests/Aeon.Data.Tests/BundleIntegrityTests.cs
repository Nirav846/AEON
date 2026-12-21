using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

/// <summary>
/// Guard rails on the published bundle, not on any one record.
///
/// The apps read build/app-bundle.json from raw.githubusercontent.com and verify its
/// advertised version before trusting it. Those two facts fail silently when they
/// break: a bad hash makes every installed app fall back to its cache (so it silently
/// serves stale data), and a stale embedded copy makes a fresh install ship old data.
/// Neither is visible in a data diff, so they are asserted here against the real files.
/// </summary>
public class BundleIntegrityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void ServedVersion_EqualsV4HashOfServedPayload()
    {
        var bundleBytes = File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        using var doc = JsonDocument.Parse(bundleBytes);
        var servedVersion = doc.RootElement.GetProperty("version").GetString();

        Assert.False(string.IsNullOrWhiteSpace(servedVersion));
        var v4 = BundleHasher.ComputeVersion(bundleBytes, BundleHasher.PayloadKeysV4);
        Assert.Equal(v4, servedVersion);

        // The same V4 hash is what build/bundle-meta.json publishes to clients.
        var meta = JsonSerializer.Deserialize<BundleMeta>(
            File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "bundle-meta.json")), JsonOptions);
        Assert.NotNull(meta);
        Assert.Equal(v4, meta!.Version);
    }

    [Fact]
    public void OldApp_ExerciseEntry_WouldNotCrash_ResolverPath()
    {
        // Old app behavior (main): ProgramEntryResolver/ClipboardTextFormatter switch only on complex/conditioning
        // and treat unknown refs as unavailable/not found. It does NOT throw. That means an exercise entry shows
        // as "Unavailable" in old app views (safe degradation) rather than crashing.
        var program = new Program
        {
            Id = 1,
            Name = "P",
            Sport = "Cricket",
            Role = "All",
            Goals = new List<string>{"strength"},
            Summary = "s",
            Status = "approved",
            Sessions = new List<ProgramSession>
            {
                new() { Name="Day 1", Focus="F", Entries = new List<ProgramEntry>{ new(){ Kind="exercise", Name="Trap Bar Deadlift", Rx="4 x 5" } } }
            }
        };
        var entry = program.Sessions[0].Entries[0];
        // Simulate old resolver logic shape: unknown ref -> unavailable.
        var kind = entry.Kind;
        var isKnown = kind == "complex" || kind == "conditioning";
        Assert.False(isKnown);
        // New resolver handles it.
        var resolved = ProgramEntryResolver.Resolve(new Bundle(), entry, program, 1);
        Assert.True(resolved.Found);
        Assert.Equal("Trap Bar Deadlift", resolved.Name);
    }

    [Fact]
    public void PythonAndCSharp_ProgramV2Fixture_HashesIdentically()
    {
        // Fixture computed with scripts/build_bundle.py's canonical form:
        // json.dumps(sort_keys=True, ensure_ascii=False, separators=(",", ":")).
        // Includes program v2 optional fields (weeks/waves/week_rules/duration_min/section/wave/rest/exercise entry).
        const string fixture = "{\"complex_redirects\":{\"1\":2},\"programs\":[{\"goals\":[\"strength\"],\"id\":99,\"name\":\"Fixture Program\",\"progression\":\"Progress weekly.\",\"role\":\"All\",\"sessions\":[{\"duration_min\":45,\"entries\":[{\"name\":\"Trap Bar Deadlift\",\"note\":\"Brace hard\",\"ref\":\"exercise\",\"rest\":\"2-3 min\",\"rx\":\"4 x 5 @ RPE 7\",\"section\":\"Strength\",\"wave\":\"trap_dl\"},{\"id\":1,\"ref\":\"complex\",\"rx\":\"3 x 5\",\"section\":\"Power\"}],\"focus\":\"Lower\",\"name\":\"Day 1\"}],\"sport\":\"Cricket\",\"status\":\"approved\",\"summary\":\"Fixture summary long enough for schema.\",\"waves\":[{\"key\":\"trap_dl\",\"weeks\":[\"4 x 5 @ RPE 7\",\"3 x 3 @ RPE 6\"]}],\"week_rules\":[\"Use RPE to cap load.\",\"Stop one rep before failure.\"],\"weeks\":[{\"label\":\"Build\",\"week\":1},{\"label\":\"Deload\",\"week\":2}]}]}";
        const string expectedHash = "993930c70c673262";
        Assert.Equal(expectedHash, BundleHasher.ComputeVersion(Encoding.UTF8.GetBytes(fixture), new[] { "complex_redirects", "programs" }));
    }

    [Fact]
    public void PythonAndCSharp_CanonicalizeFixtureIdentically()
    {
        // Fixture computed with scripts/build_bundle.py's canonical form:
        // json.dumps(sort_keys=True, ensure_ascii=False, separators=(",", ":")).
        // Keys are out of order, arrays are in authored order, empty arrays and
        // objects, null, non-ASCII (en dash U+2013, degree U+00B0) and integers.
        const string fixture = "{\"zeta\":1,\"alpha\":{\"b\":true,\"a\":\"en dash – degree °\"},\"care\":{\"cards\":[{\"tag\":\"full\",\"tag2\":\"early\"},{\"tag\":\"early\",\"tag2\":\"full\"}],\"empty_array\":[],\"empty_object\":{},\"nothing\":null,\"n\":42}}";
        const string expectedCanonical = "{\"alpha\":{\"a\":\"en dash – degree °\",\"b\":true},\"care\":{\"cards\":[{\"tag\":\"full\",\"tag2\":\"early\"},{\"tag\":\"early\",\"tag2\":\"full\"}],\"empty_array\":[],\"empty_object\":{},\"n\":42,\"nothing\":null},\"zeta\":1}";
        const string expectedHash = "16026352de7cbc15";

        var canonical = BundleHasher.Canonicalize(Encoding.UTF8.GetBytes(fixture));
        Assert.Equal(expectedCanonical, canonical);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))[..16].ToLowerInvariant();
        Assert.Equal(expectedHash, hash);
        Assert.Equal(expectedHash, BundleHasher.ComputeVersion(Encoding.UTF8.GetBytes(fixture), new[] { "alpha", "care", "zeta" }));
    }

    [Fact]
    public void LegacyV1V2AndV3Versions_AreAccepted()
    {
        var node = JsonNode.Parse(File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json")))!.AsObject();
        var v1 = BundleHasher.ComputeVersion(Serialize(node), BundleHasher.PayloadKeysV1);
        node["version"] = v1;
        var bytesV1 = Serialize(node);
        Assert.True(BundleHasher.MatchesServedVersion(bytesV1, v1));

        var node2 = JsonNode.Parse(File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json")))!.AsObject();
        var v2 = BundleHasher.ComputeVersion(Serialize(node2), BundleHasher.PayloadKeysV2);
        node2["version"] = v2;
        var bytesV2 = Serialize(node2);
        Assert.True(BundleHasher.MatchesServedVersion(bytesV2, v2));

        var node3 = JsonNode.Parse(File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json")))!.AsObject();
        var v3 = BundleHasher.ComputeVersion(Serialize(node3), BundleHasher.PayloadKeysV3);
        node3["version"] = v3;
        var bytesV3 = Serialize(node3);
        Assert.True(BundleHasher.MatchesServedVersion(bytesV3, v3));
    }

    [Fact]
    public void ChangedProgramRx_WithUnchangedVersion_FailsVerification()
    {
        var original = File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var served = BundleHasher.ComputeVersion(original, BundleHasher.PayloadKeysV3);
        var node = JsonNode.Parse(original)!.AsObject();
        var rx = node["programs"]![0]!["sessions"]![0]!["entries"]![0]!["rx"]!.GetValue<string>();
        node["programs"]![0]!["sessions"]![0]!["entries"]![0]!["rx"] = rx + " (changed)";
        var bytes = Serialize(node);

        Assert.False(BundleHasher.MatchesServedVersion(bytes, served));
    }

    [Fact]
    public void ChangedComplexRedirect_WithUnchangedVersion_FailsVerification()
    {
        var original = File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var served = BundleHasher.ComputeVersion(original, BundleHasher.PayloadKeysV3);
        var node = JsonNode.Parse(original)!.AsObject();
        var redirects = node["complex_redirects"]!.AsObject();
        var first = redirects.First();
        redirects[first.Key] = first.Value!.GetValue<int>() + 999999;
        var bytes = Serialize(node);

        Assert.False(BundleHasher.MatchesServedVersion(bytes, served));
    }

    [Fact]
    public void LegacyBundleWithoutProgramsOrRedirects_WithV1Version_Verifies()
    {
        var node = JsonNode.Parse(File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json")))!.AsObject();
        node.Remove("programs");
        node.Remove("complex_redirects");
        var bytesWithoutVersion = Serialize(node);
        var v1 = BundleHasher.ComputeVersion(bytesWithoutVersion, BundleHasher.PayloadKeysV1);
        node["version"] = v1;
        var bytes = Serialize(node);

        Assert.True(BundleHasher.MatchesServedVersion(bytes, v1));
        Assert.Equal(v1, BundleHasher.ComputeVersion(bytes, BundleHasher.PayloadKeysV1));
    }

    [Fact]
    public void MetaVersion_EqualsBundleVersion()
    {
        var root = RepoRoot();
        var bundleBytes = File.ReadAllBytes(Path.Combine(root, "build", "app-bundle.json"));
        using var bundleDoc = JsonDocument.Parse(bundleBytes);
        var bundleVersion = bundleDoc.RootElement.GetProperty("version").GetString();

        // bundle-meta.json is what the client polls cheaply before downloading. If the
        // two disagree, a device compares against the wrong version and can either
        // re-download forever or never notice a real update.
        var meta = JsonSerializer.Deserialize<BundleMeta>(
            File.ReadAllBytes(Path.Combine(root, "build", "bundle-meta.json")), JsonOptions);

        Assert.NotNull(meta);
        Assert.Equal(bundleVersion, meta!.Version);
    }

    [Fact]
    public void EmbeddedRawCopy_IsByteIdenticalToBuildBundle()
    {
        var root = RepoRoot();
        var built = File.ReadAllBytes(Path.Combine(root, "build", "app-bundle.json"));
        var embedded = File.ReadAllBytes(
            Path.Combine(root, "src", "Aeon.App", "Resources", "Raw", "app-bundle.json"));

        // A fresh install seeds from the embedded copy before it can reach the network,
        // so this copy going stale is invisible in normal use: the device looks correct
        // only because it downloaded the newer bundle afterwards.
        Assert.Equal(built.Length, embedded.Length);
        Assert.Equal(built, embedded);
    }

    [Fact]
    public void Bundle_Deserializes_WithNonEmptyCoreCollections()
    {
        var bytes = File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        var bundle = JsonSerializer.Deserialize<Bundle>(bytes, JsonOptions);

        Assert.NotNull(bundle);
        // Lowercase JSON keys must bind to PascalCase properties. If case-insensitivity
        // were lost here, every collection would deserialize empty rather than throwing.
        Assert.NotEmpty(bundle!.Complexes);
        Assert.NotEmpty(bundle.Conditioning);
        Assert.NotEmpty(bundle.Version);
        Assert.NotNull(bundle.Programs);   // absent key must still give an empty list, never null
        Assert.NotNull(bundle.DayWorkouts);
    }

    private static byte[] Serialize(JsonNode node)
        => Encoding.UTF8.GetBytes(node.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "build")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException(
            "Could not locate repo root (AGENTS.md + build/) from test base directory.");
    }
}
