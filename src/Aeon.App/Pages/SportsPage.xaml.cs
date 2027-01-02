using Aeon.App.Services;
using Microsoft.Extensions.DependencyInjection;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class SportsPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly BackupService? _backup;
    private bool _restorePrompted;

    public SportsPage(BundleService bundle, BackupService? backup = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _backup = backup;
        ThemeBindings.BindThemeImage(SearchItem, ToolbarItem.IconImageSourceProperty, "search_light.png", "search_dark.png");
        ThemeBindings.BindThemeImage(FavouritesItem, ToolbarItem.IconImageSourceProperty, "pin_outline_light.png", "pin_outline_dark.png");
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
        _backup?.EnsureSubscribed();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (!_restorePrompted && _backup is not null)
        {
            _restorePrompted = true;
            await _backup.MaybePromptRestoreOnLaunchAsync(this);
        }

        // Fire-and-forget: an update prompt must never hold up the browse list, and the
        // service swallows its own network failures.
        _ = UpdateService.PromptIfAvailableAsync(this);

        if (_bundle.Data is not null)
        {
            Populate();
            return;
        }

        Loading.IsVisible = Loading.IsRunning = true;
        await _bundle.LoadAsync();
        Loading.IsVisible = Loading.IsRunning = false;

        if (_bundle.Data is null)
        {
            FooterLabel.Text = $"No data: {_bundle.Error}";
            FooterLabel.IsVisible = true;
            return;
        }

        Populate();
    }

    private void Populate()
    {
        SportsList.ItemsSource = BrowseQuery.Sports(_bundle.Data!.Complexes, AppPrefs.Instance).ToList();

        var source = _bundle.ServedFromEmbeddedFallback
            ? "bundled copy (cache unusable)"
            : _bundle.Status == BundleLoadStatus.FromCacheOffline
                ? "offline-cache"
                : _bundle.Status?.ToString();

        FooterLabel.Text =
            $"bundle {_bundle.Version} · {_bundle.Data!.GeneratedAt:yyyy-MM-dd} · {source}";
    }

    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SearchPage(_bundle));
    }

    private async void OnLibraryClicked(object? sender, EventArgs e)
    {
        if (_bundle.Data is null) await _bundle.LoadAsync();
        await Navigation.PushAsync(new LibraryPage(_bundle));
    }

    private async void OnFavouritesClicked(object? sender, EventArgs e)
    {
        var services = Application.Current?.Handler?.MauiContext?.Services;
        await Navigation.PushAsync(new FavouritesPage(_bundle,
            services?.GetService<PinStore>() ?? new PinStore(FileSystem.AppDataDirectory),
            services?.GetService<WorkoutStore>() ?? new WorkoutStore()));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SettingsPage());
    }

    private async void OnSportSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not SportRow row)
        {
            return;
        }

        SportsList.SelectedItem = null;
        await Navigation.PushAsync(new RolesPage(_bundle, row.Name));
    }
}