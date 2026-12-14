using System.Text.Json;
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
    public void ServedVersion_EqualsHashOfServedPayload()
    {
        var bundleBytes = File.ReadAllBytes(Path.Combine(RepoRoot(), "build", "app-bundle.json"));
        using var doc = JsonDocument.Parse(bundleBytes);
        var servedVersion = doc.RootElement.GetProperty("version").GetString();

        Assert.False(string.IsNullOrWhiteSpace(servedVersion));
        Assert.True(
            BundleHasher.MatchesServedVersion(bundleBytes, servedVersion!),
            "build/app-bundle.json does not hash to its own advertised version. Every installed " +
            "app would reject this bundle and fall back to its cached copy.");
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
    }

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
