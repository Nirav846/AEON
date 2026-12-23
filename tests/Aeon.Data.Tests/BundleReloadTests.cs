using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BundleReloadTests
{
    [Fact]
    public void Evaluate_ForceWithOfflineCache_KeepsPreviousAndFails()
    {
        var previous = new Bundle { Version = "old", GeneratedAt = DateTimeOffset.UtcNow };
        var result = new BundleLoadResult { Status = BundleLoadStatus.FromCacheOffline, Bundle = previous, Error = "offline" };

        var decision = BundleReloadResult.Evaluate(force: true, previous, result);

        Assert.Equal(BundleReloadOutcome.Failed, decision.Outcome);
        Assert.Same(previous, decision.Bundle);
        Assert.Equal("Could not check. Try again in a few minutes.", decision.UserMessage);
    }

    [Fact]
    public void Evaluate_ForceWithSameVersion_IsAlreadyCurrent()
    {
        var previous = new Bundle { Version = "v1", GeneratedAt = DateTimeOffset.UtcNow };
        var loaded = new Bundle { Version = "v1", GeneratedAt = DateTimeOffset.UtcNow };
        var result = new BundleLoadResult { Status = BundleLoadStatus.CacheCurrent, Bundle = loaded };

        var decision = BundleReloadResult.Evaluate(force: true, previous, result);

        Assert.Equal(BundleReloadOutcome.AlreadyCurrent, decision.Outcome);
        Assert.Same(loaded, decision.Bundle);
        Assert.Equal("Already up to date.", decision.UserMessage);
    }

    [Fact]
    public void Evaluate_ForceWithNewVersion_IsUpdated()
    {
        var previous = new Bundle { Version = "v1", GeneratedAt = DateTimeOffset.UtcNow };
        var loaded = new Bundle { Version = "v2", GeneratedAt = DateTimeOffset.UtcNow };
        var result = new BundleLoadResult { Status = BundleLoadStatus.Downloaded, Bundle = loaded };

        var decision = BundleReloadResult.Evaluate(force: true, previous, result);

        Assert.Equal(BundleReloadOutcome.Updated, decision.Outcome);
        Assert.Same(loaded, decision.Bundle);
        Assert.Equal("Updated.", decision.UserMessage);
    }
}
