using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class ComplexesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly string _sport;
    private readonly string _role;
    private readonly string _category;

    public ComplexesPage(BundleService bundle, string sport, string role, string category)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        _sport = sport;
        _role = role;
        _category = category;
        Title = category;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle.Data is null) return;
        if (_pins is not null) await _pins.LoadAsync();
        IdeasList.ItemsSource = BrowseQuery.Ideas(_bundle.Data.Complexes, _sport, _role, _category, Preferences.Default, _pins?.Pins, _bundle.Data.ComplexRedirects).ToList();
    }

    private async void OnIdeaSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not IdeaRow row)
        {
            return;
        }

        IdeasList.SelectedItem = null;
        await Navigation.PushAsync(new ComplexDetailPage(_bundle, row.Complex));
    }
}