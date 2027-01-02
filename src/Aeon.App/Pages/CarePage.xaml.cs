using Aeon.App.Services;
using Microsoft.Extensions.DependencyInjection;
using Aeon.Data;
using Microsoft.Maui.Controls;

namespace Aeon.App.Pages;

/// <summary>
/// Care landing page: a 2 x 4 grid of body areas plus search across cards.
/// Care is a gym-floor lookup, not a clinical assessment.
/// </summary>
public partial class CarePage : ContentPage
{
    private readonly BundleService _bundle;

    public CarePage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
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

        await _bundle.LoadAsync();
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
        var areas = CareResolver.Areas(_bundle.Data).ToArray();
        // Eight areas are shown as four rows of two, in display_order. Rows are
        // created from the data so a future ninth area cannot overflow the grid.
        AreaGrid.Clear();
        AreaGrid.RowDefinitions.Clear();
        for (var row = 0; row < (areas.Length + 1) / 2; row++)
        {
            AreaGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }
        for (var i = 0; i < areas.Length; i++)
        {
            var area = areas[i];
            var frame = new Border
            {
                Style = (Style)Application.Current!.Resources["CardBorder"],
                Margin = new Thickness(0),
                Padding = new Thickness(12),
                MinimumHeightRequest = 72,
                Content = new Label
                {
                    Text = area.Name,
                    Style = (Style)Application.Current.Resources["CardTitle"],
                    VerticalTextAlignment = TextAlignment.Center,
                    HorizontalTextAlignment = TextAlignment.Center,
                }
            };
            var captured = area;
            frame.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(async () => await OpenAreaAsync(captured))
            });
            AreaGrid.Add(frame, i % 2, i / 2);
        }
        FooterLabel.Text = $"{areas.Length} areas · {_bundle.Data!.Care.Cards.Count} cards";
        ApplySearch();
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
        => ApplySearch();

    private void ApplySearch()
    {
        var query = SearchBox.Text ?? string.Empty;
        var searching = !string.IsNullOrWhiteSpace(query);
        AreaGrid.IsVisible = !searching;
        Results.IsVisible = searching;
        SearchHint.IsVisible = searching;
        SearchHint.Text = searching ? $"Results for “{query.Trim()}”" : string.Empty;
        if (!searching)
        {
            EmptyLabel.IsVisible = false;
            return;
        }
        var hits = CareResolver.Search(_bundle.Data, query);
        Results.ItemsSource = hits;
        EmptyLabel.IsVisible = hits.Count == 0;
    }

    private async void OnResultSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CareCard card) return;
        ((CollectionView)sender!).SelectedItem = null;
        await OpenCardAsync(card);
    }

    private Task OpenAreaAsync(CareBodyArea area)
        => Navigation.PushAsync(new CareAreaPage(_bundle, area));

    private Task OpenCardAsync(CareCard card)
        => Navigation.PushAsync(new CareCardDetailPage(_bundle, card));

    private async void OnSearchClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new SearchPage(_bundle));

    private async void OnFavouritesClicked(object? sender, EventArgs e)
    {
        var services = Application.Current?.Handler?.MauiContext?.Services;
        await Navigation.PushAsync(new FavouritesPage(_bundle,
            services?.GetService<PinStore>() ?? new PinStore(FileSystem.AppDataDirectory),
            services?.GetService<WorkoutStore>() ?? new WorkoutStore()));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
        => await Navigation.PushAsync(new SettingsPage());
}
