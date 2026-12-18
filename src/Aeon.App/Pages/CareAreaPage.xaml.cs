using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

/// <summary>One body area's Care cards, in authored display order.</summary>
public partial class CareAreaPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly CareBodyArea _area;

    public CareAreaPage(BundleService bundle, CareBodyArea area)
    {
        InitializeComponent();
        _bundle = bundle;
        _area = area;
        Title = area.Name;
        var cards = CareResolver.CardsForArea(bundle.Data, area.AreaId);
        Cards.ItemsSource = cards;
        ComingSoon.IsVisible = cards.Count == 0;
        Cards.IsVisible = cards.Count > 0;
        FooterLabel.Text = $"{cards.Count} card{(cards.Count == 1 ? "" : "s")}";
    }

    private async void OnCardSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CareCard card) return;
        ((CollectionView)sender!).SelectedItem = null;
        await Navigation.PushAsync(new CareCardDetailPage(_bundle, card));
    }
}
