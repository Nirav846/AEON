using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class RolesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly string _sport;
    private readonly Aeon.Data.IPreferences _prefs;

    public RolesPage(BundleService bundle, string sport, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _sport = sport;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
        Title = sport;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (RolesList.ItemsSource is not null || _bundle.Data is null)
        {
            return;
        }

        RolesList.ItemsSource = BrowseQuery.Roles(_bundle.Data.Complexes, _sport, _prefs).ToList();
    }

    private async void OnRoleSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not RoleRow row)
        {
            return;
        }

        RolesList.SelectedItem = null;
        await Navigation.PushAsync(new CategoriesPage(_bundle, _sport, row.Role));
    }
}