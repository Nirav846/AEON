using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class FlagStoreTests
{
    [Fact]
    public async Task RoundTrip_SaveAndReload()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aeon-flag-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new FlagStore(dir);
            await store.LoadAsync();
            await store.AddAsync(FlagEntry.ForInt("complex", 12, "Squat", FlagReason.CueUnclear, "needs better cue", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));

            var store2 = new FlagStore(dir);
            await store2.LoadAsync();
            var item = Assert.Single(store2.Flags);
            Assert.Equal("complex", item.Type);
            Assert.Equal("12", item.IdKey());
            Assert.Equal("Squat", item.Name);
            Assert.Equal(FlagReason.CueUnclear, item.Reason);
            Assert.Equal("needs better cue", item.Note);
            Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), item.CreatedUtc);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public async Task CorruptFile_DoesNotCrash_ArchivesAndStartsEmpty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aeon-flag-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var main = Path.Combine(dir, "flags.json");
            await File.WriteAllTextAsync(main, "{ not json");

            var store = new FlagStore(dir);
            await store.LoadAsync();

            Assert.Empty(store.Flags);
            Assert.NotNull(store.Notice);
            Assert.Contains("unreadable", store.Notice!, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(main));
            Assert.Single(Directory.GetFiles(dir, "flags.json.corrupt-*"));

            // usable after corruption
            await store.AddAsync(FlagEntry.ForString("care_card", "knee-pain", "Knee Pain", FlagReason.Other, null, DateTimeOffset.UtcNow));
            Assert.Single(store.Flags);
            Assert.True(File.Exists(main));
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void CopyAll_FormatsPlainText()
    {
        var text = FlagTextFormatter.CopyAll(new[]
        {
            FlagEntry.ForInt("complex", 12, "Squat", FlagReason.CueUnclear, "needs cue", new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)),
            FlagEntry.ForString("care_card", "knee-pain", "Knee Pain", FlagReason.Other, null, new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero)),
        });

        Assert.Contains("Type: complex", text);
        Assert.Contains("Id: 12", text);
        Assert.Contains("Name: Squat", text);
        Assert.Contains("Reason: Cue unclear", text);
        Assert.Contains("Note: needs cue", text);
        Assert.Contains("Date: 2026-01-02 03:04:05 UTC", text);
        Assert.Contains("Type: care_card", text);
        Assert.Contains("Id: knee-pain", text);
        Assert.Contains("Note: ", text);
    }
}
