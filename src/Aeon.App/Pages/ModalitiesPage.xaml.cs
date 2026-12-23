using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

/// <summary>Modalities within one conditioning sport.</summary>
public partial class ModalitiesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly string _sport;
    private readonly Aeon.Data.IPreferences _prefs;

    public ModalitiesPage(BundleService bundle, string sport, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _sport = sport;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
        HeaderLabel.Text = sport;
        Title = sport;
        Populate();
    }

    private void Populate()
    {
        ModalitiesList.ItemsSource = ConditioningBrowseQuery.Modalities(_bundle.Data!.Conditioning, _sport, _prefs);
    }

    private async void OnModalitySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ConditioningModalityRow row)
        {
            return;
        }

        ModalitiesList.SelectedItem = null;
        await Navigation.PushAsync(new ProtocolsPage(_bundle, _sport, row.Modality));
    }
}
