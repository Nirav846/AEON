using Aeon.Data;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace Aeon.App.Pages;

public partial class FlaggedItemsPage : ContentPage
{
    private readonly FlagStore _flags;

    public FlaggedItemsPage(FlagStore flags)
    {
        InitializeComponent();
        _flags = flags;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _flags.LoadAsync();
        Refresh();
    }

    private void Refresh()
    {
        var items = _flags.Flags.OrderByDescending(f => f.CreatedUtc).ToList();
        FlagsList.ItemsSource = items;
        CountLabel.Text = items.Count == 1 ? "1 flagged item" : $"{items.Count} flagged items";
        EmptyLabel.IsVisible = items.Count == 0;
        FlagsList.IsVisible = items.Count > 0;
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not FlagEntry entry) return;
        await _flags.DeleteAsync(entry);
        Refresh();
    }

    private async void OnCopyAll(object? sender, EventArgs e)
    {
        var text = FlagTextFormatter.CopyAll(_flags.Flags.OrderByDescending(f => f.CreatedUtc).ToList());
        if (string.IsNullOrWhiteSpace(text))
        {
            await DisplayAlertAsync("Nothing to copy", "There are no flagged items.", "OK");
            return;
        }
        await Clipboard.Default.SetTextAsync(text);
        await DisplayAlertAsync("Copied", "Flagged items copied to clipboard.", "OK");
    }

    private async void OnClearAll(object? sender, EventArgs e)
    {
        if (_flags.Flags.Count == 0)
        {
            await DisplayAlertAsync("Nothing to clear", "There are no flagged items.", "OK");
            return;
        }
        var ok = await DisplayAlertAsync("Clear all flags?", "This removes all flagged items from this device.", "Clear all", "Cancel");
        if (!ok) return;
        await _flags.ClearAsync();
        Refresh();
    }
}
