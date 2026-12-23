namespace Aeon.Data;

public enum BundleReloadOutcome
{
    AlreadyLoaded,
    Updated,
    AlreadyCurrent,
    Failed,
}

public sealed record BundleReloadResult(BundleReloadOutcome Outcome, Bundle? Bundle, string? Error = null)
{
    public string UserMessage => Outcome switch
    {
        BundleReloadOutcome.Updated => "Updated.",
        BundleReloadOutcome.AlreadyCurrent => "Already up to date.",
        BundleReloadOutcome.Failed => "Could not check. Try again in a few minutes.",
        _ => "Already up to date.",
    };

    public static BundleReloadResult Evaluate(bool force, Bundle? previous, BundleLoadResult result)
    {
        if (previous is not null && !force)
        {
            return new BundleReloadResult(BundleReloadOutcome.AlreadyLoaded, previous);
        }

        if (force && result.Status == BundleLoadStatus.FromCacheOffline && previous is not null)
        {
            return new BundleReloadResult(BundleReloadOutcome.Failed, previous, result.Error);
        }

        if (result.Bundle is not null)
        {
            var updated = previous is null || !string.Equals(previous.Version, result.Bundle.Version, StringComparison.Ordinal);
            return new BundleReloadResult(updated ? BundleReloadOutcome.Updated : BundleReloadOutcome.AlreadyCurrent, result.Bundle, result.Error);
        }

        if (previous is not null)
        {
            return new BundleReloadResult(BundleReloadOutcome.Failed, previous, result.Error);
        }

        return new BundleReloadResult(BundleReloadOutcome.Failed, null, result.Error);
    }
}
