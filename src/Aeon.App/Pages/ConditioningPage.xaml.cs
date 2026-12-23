using Aeon.App.Services;
using Microsoft.Extensions.DependencyInjection;
using Aeon.Data;

namespace Aeon.App.Pages;

/// <summary>Conditioning protocols grouped by sport, then by modality.</summary>
public partial class ConditioningPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly Aeon.Data.IPreferences _prefs;

    public ConditioningPage(BundleService bundle, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
        ThemeBindings.BindThemeImage(SearchItem, ToolbarItem.IconImageSourceProperty, "search_light.png", "search_dark.png");
        ThemeBindings.BindThemeImage(FavouritesItem, ToolbarItem.IconImageSourceProperty, "pin_outline_light.png", "pin_outline_dark.png");
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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
            return;
        }

        Populate();
    }

    private void Populate()
    {
        var rows = ConditioningBrowseQuery.Sports(_bundle.Data!.Conditioning, _prefs);
        SportsList.ItemsSource = rows;
        FooterLabel.Text = $"{rows.Count} sports · {_bundle.Data.Conditioning.Count} protocols";
    }

    private async void OnSportSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ConditioningSportRow row)
        {
            return;
        }

        SportsList.SelectedItem = null;
        await Navigation.PushAsync(new ModalitiesPage(_bundle, row.Name));
    }

    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SearchPage(_bundle));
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
}
