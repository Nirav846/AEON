using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class PinStoreTests
{
    [Fact]
    public async Task CorruptFile_DoesNotCrash_ArchivesAndStartsEmpty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aeon-pin-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var main = Path.Combine(dir, "pins.json");
            await File.WriteAllTextAsync(main, "{ not json");

            var store = new PinStore(dir);
            await store.LoadAsync();

            Assert.Empty(store.Pins);
            Assert.NotNull(store.Notice);
            Assert.Contains("unreadable", store.Notice!, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(main)); // archived, not overwritten
            Assert.Single(Directory.GetFiles(dir, "pins.json.corrupt-*"));

            // store remains usable after corrupt file
            await store.ToggleDayWorkoutAsync(1, "Day 1");
            Assert.True(PinRules.IsDayWorkoutPinned(store.Pins, 1));
            Assert.True(File.Exists(main));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public async Task CorruptMain_RestoresFromBackup()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aeon-pin-store-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new PinStore(dir);
            await store.LoadAsync();
            await store.ToggleComplexAsync(5, "C5"); // creates main (no bak yet)
            await store.ToggleComplexAsync(6, "C6"); // copies main([5]) to bak, writes main([5,6])

            var bak = Path.Combine(dir, "pins.json.bak");
            Assert.True(File.Exists(bak));

            // corrupt main
            await File.WriteAllTextAsync(Path.Combine(dir, "pins.json"), "BROKEN");

            var store2 = new PinStore(dir);
            await store2.LoadAsync();

            Assert.NotNull(store2.Notice);
            Assert.Contains("restored from backup", store2.Notice!, StringComparison.OrdinalIgnoreCase);
            // backup contained state before second toggle => only id 5
            Assert.True(PinRules.IsComplexPinned(store2.Pins, 5));
            Assert.False(PinRules.IsComplexPinned(store2.Pins, 6));
            Assert.Single(Directory.GetFiles(dir, "pins.json.corrupt-*")); // corrupt main archived
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
