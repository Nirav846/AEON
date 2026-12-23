using System.Text.Json;
using Aeon.Data;

namespace Aeon.App.Services;

/// <summary>
/// Loads the published bundle through the tested Aeon.Data layer. On first run the
/// shipped app-bundle.json (a copy of the frozen, verified build artifact) seeds the
/// cache, so a fresh install with no network is the FromCacheOffline state rather than
/// a failure. From then on BundleFetcher owns download, hash verification and caching,
/// exactly as it does for the CLI.
///
/// Fail-safe contract: a read-only browser that shows an empty list looks broken, so
/// there are two independent sources and a corrupt cache is never the last word.
///   1. the cache, which BundleFetcher writes only after both a hash check and a clean
///      parse, so a bad download can never displace a good one;
///   2. the bundle inside the APK, verified the same way a download would be.
/// If the fetcher returns nothing (no network AND an unusable cache), the embedded copy
/// is loaded instead, and the caller is told so via ServedFromEmbeddedFallback.
/// </summary>
public sealed class BundleService
{
    private const string EmbeddedAssetName = "app-bundle.json";

    private readonly BundleFetcher _fetcher;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public BundleService(BundleFetcher fetcher) => _fetcher = fetcher;

    public Bundle? Data { get; private set; }
    public BundleLoadStatus? Status { get; private set; }
    public string? Error { get; private set; }
    public bool IsLoaded => Data is not null;
    public string? Version => Data?.Version;

    /// <summary>
    /// True when the fetcher had nothing usable and the copy shipped in the APK is what
    /// is on screen. Reported in the footer rather than hidden, so a stale-looking app is
    /// never mistaken for a fresh one.
    /// </summary>
    public bool ServedFromEmbeddedFallback { get; private set; }

    public async Task LoadAsync() => await LoadCoreAsync(force: false);

    /// <summary>
    /// Re-checks for new data and reloads into memory when a newer bundle is available.
    /// Existing data is preserved on failure or when the cache is already current.
    /// </summary>
    public async Task<BundleReloadResult> ReloadAsync() => await LoadCoreAsync(force: true);

    private async Task<BundleReloadResult> LoadCoreAsync(bool force)
    {
        if (Data is not null && !force)
        {
            return new BundleReloadResult(BundleReloadOutcome.AlreadyLoaded, Data);
        }

        var previous = Data;
        await SeedCacheFromEmbeddedIfMissingAsync();

        var result = await _fetcher.LoadAsync();
        var decision = BundleReloadResult.Evaluate(force, previous, result);

        if (decision.Outcome == BundleReloadOutcome.Failed && previous is not null)
        {
            Status = result.Status;
            Error = result.Error;
            return decision;
        }

        Status = result.Status;
        Error = result.Error;

        if (result.Bundle is not null)
        {
            Data = result.Bundle;
            ServedFromEmbeddedFallback = false;
            return decision;
        }

        if (previous is not null)
        {
            return decision;
        }

        // Last resort. Reached only when the cache is unusable and there is no
        // network. Repairing the cache here as well means the app does not stay
        // degraded on every subsequent offline launch.
        var embedded = await TryLoadEmbeddedAsync();
        if (embedded is not null)
        {
            Data = embedded.Value.Bundle;
            ServedFromEmbeddedFallback = true;
            TryWriteCache(embedded.Value.Bytes, embedded.Value.Bundle.Version);
            return new BundleReloadResult(BundleReloadOutcome.Updated, Data, Error);
        }

        return decision;
    }

    /// <summary>
    /// Seeds when there is no cache. Also replaces an OLDER cache when the embedded
    /// bundle is newer (app update shipped a newer bundle) so new content appears on
    /// first launch after update. Never discards a cache that is newer than the
    /// embedded bundle (a downloaded data update must not be rolled back).
    /// </summary>
    private async Task SeedCacheFromEmbeddedIfMissingAsync()
    {
        var embedded = await TryLoadEmbeddedAsync();
        if (embedded is null)
        {
            return;
        }
        try
        {
            _fetcher.SeedCacheIfMissingOrOlder(embedded.Value.Bytes, embedded.Value.Bundle.Version, embedded.Value.Bundle.GeneratedAt);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The cache is an optimisation.
        }
    }

    /// <summary>
    /// Reads the bundle packaged in the APK and verifies it exactly as a download would
    /// be: parse, then recompute the version and compare. A corrupt or truncated asset
    /// no-ops and the caller falls through.
    /// </summary>
    private async Task<(Bundle Bundle, byte[] Bytes)?> TryLoadEmbeddedAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync(EmbeddedAssetName);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var bytes = buffer.ToArray();

            var bundle = JsonSerializer.Deserialize<Bundle>(bytes, _json);
            if (bundle is null || string.IsNullOrEmpty(bundle.Version))
            {
                return null;
            }
            if (!BundleHasher.MatchesServedVersion(bytes, bundle.Version))
            {
                return null;
            }

            return (bundle, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Embedded asset unavailable on this platform: the fetcher's network path
            // is the only source, and it will surface its own failure state.
            return null;
        }
    }

    private void TryWriteCache(byte[] bundleBytes, string version)
    {
        try
        {
            Directory.CreateDirectory(_fetcher.CacheDirectory);
            File.WriteAllBytes(
                Path.Combine(_fetcher.CacheDirectory, "app-bundle.json"), bundleBytes);
            File.WriteAllBytes(
                Path.Combine(_fetcher.CacheDirectory, "bundle-meta.json"),
                JsonSerializer.SerializeToUtf8Bytes(new BundleMeta { Version = version }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The cache is an optimisation. Failing to write it costs a slower next
            // launch, not correctness, since the embedded asset is verified on read.
        }
    }
}