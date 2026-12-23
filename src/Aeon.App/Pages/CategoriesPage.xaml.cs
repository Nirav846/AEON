using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class CategoriesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly string _sport;
    private readonly string _role;
    private readonly Aeon.Data.IPreferences _prefs;

    public CategoriesPage(BundleService bundle, string sport, string role, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _sport = sport;
        _role = role;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
        Title = $"{sport} · {role}";
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (CategoriesList.ItemsSource is not null || _bundle.Data is null)
        {
            return;
        }

        CategoriesList.ItemsSource = BrowseQuery.Categories(_bundle.Data.Complexes, _sport, _role, _prefs).ToList();
    }

    private async void OnCategorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CategoryRow row)
        {
            return;
        }

        CategoriesList.SelectedItem = null;
        await Navigation.PushAsync(new ComplexesPage(_bundle, _sport, _role, row.Category));
    }
}