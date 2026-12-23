using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

/// <summary>Protocols for one sport + modality.</summary>
public partial class ProtocolsPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly string _sport;
    private readonly string _modality;
    private readonly Aeon.Data.IPreferences _prefs;

    public ProtocolsPage(BundleService bundle, string sport, string modality, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        _sport = sport;
        _modality = modality;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
        HeaderLabel.Text = $"{sport} - {modality}";
        Title = modality;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        Populate();
    }

    private void Populate()
    {
        var items = ConditioningBrowseQuery.Protocols(_bundle.Data!.Conditioning, _sport, _modality, _prefs, _pins?.Pins);
        ProtocolsList.ItemsSource = items
            .Select(item => new ProtocolRow(item.Protocol, item.IsAlsoSuit, item.AlsoSuitsNote, item.IsPinned))
            .ToList();
    }

    private async void OnProtocolSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ProtocolRow row)
        {
            return;
        }

        ProtocolsList.SelectedItem = null;
        await Navigation.PushAsync(new ProtocolDetailPage(_bundle, row.Protocol));
    }
}
