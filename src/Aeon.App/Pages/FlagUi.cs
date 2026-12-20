using Aeon.Data;

namespace Aeon.App.Pages;

internal static class FlagUi
{
    public static async Task SaveFlagAsync(Page page, FlagStore store, string type, int id, string name)
    {
        var reason = await page.DisplayActionSheetAsync("Flag this item", "Cancel", null, FlagReason.All.ToArray());
        if (string.IsNullOrWhiteSpace(reason) || string.Equals(reason, "Cancel", StringComparison.Ordinal))
            return;

        var note = await page.DisplayPromptAsync("Optional note", "Add a short note (140 chars max)", "Save", "Skip", maxLength: 140, keyboard: Keyboard.Text);
        // null means cancel/skip depending on platform; treat null/empty as no note but still save flag? prompt says optional note.
        // If user hit Cancel on prompt we should not lose the reason selection? Better: treat null as skip note and still save.
        var entry = FlagEntry.ForInt(type, id, name, reason, note, DateTimeOffset.UtcNow);
        await store.AddAsync(entry);
        await page.DisplayAlertAsync("Flagged", "Saved on this device.", "OK");
    }

    public static async Task SaveFlagAsync(Page page, FlagStore store, string type, string cardId, string name)
    {
        var reason = await page.DisplayActionSheetAsync("Flag this item", "Cancel", null, FlagReason.All.ToArray());
        if (string.IsNullOrWhiteSpace(reason) || string.Equals(reason, "Cancel", StringComparison.Ordinal))
            return;

        var note = await page.DisplayPromptAsync("Optional note", "Add a short note (140 chars max)", "Save", "Skip", maxLength: 140, keyboard: Keyboard.Text);
        var entry = FlagEntry.ForString(type, cardId, name, reason, note, DateTimeOffset.UtcNow);
        await store.AddAsync(entry);
        await page.DisplayAlertAsync("Flagged", "Saved on this device.", "OK");
    }
}
