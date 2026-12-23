using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

/// <summary>Modalities within one conditioning sport.</summary>
public partial class ModalitiesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly string _sport;

    public ModalitiesPage(BundleService bundle, string sport)
    {
        InitializeComponent();
        _bundle = bundle;
        _sport = sport;
        HeaderLabel.Text = sport;
        Title = sport;
        Populate();
    }

    private void Populate()
    {
        ModalitiesList.ItemsSource = ConditioningBrowseQuery.Modalities(_bundle.Data!.Conditioning, _sport, Preferences.Default);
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
