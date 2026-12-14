using Aeon.App.Models;
using Aeon.App.Services;

namespace Aeon.App.Pages;

public partial class SearchPage : ContentPage
{
    private readonly BundleService _bundle;
    private List<Aeon.Data.Complex> _all = new();

    public SearchPage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle.Data is null)
        {
            await _bundle.LoadAsync();
        }

        _all = _bundle.Data?.Complexes ?? new List<Aeon.Data.Complex>();
        if (_bundle.Data is null)
        {
            EmptyLabel.Text = $"No data: {_bundle.Error}";
        }

        // The page is pushed from the Complexes toolbar, so it is the only thing the
        // user asked for: land in the field and open the keyboard straight away.
        if (string.IsNullOrEmpty(SearchInput.Text))
        {
            Dispatcher.Dispatch(() => SearchInput.Focus());
        }
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.NewTextValue))
        {
            ResultsList.ItemsSource = null;
            CountLabel.Text = string.Empty;
            EmptyLabel.Text = "Type to search the database";
            return;
        }

        var term = e.NewTextValue.Trim();
        var results = new List<SearchRow>();
        foreach (var c in _all)
        {
            var matched = Aeon.Data.ComplexSearch.MatchField(term, c);
            if (matched is not null)
            {
                results.Add(new SearchRow(c, matched));
            }
        }

        ResultsList.ItemsSource = results.OrderBy(r => r.Complex.Name, StringComparer.Ordinal).ToList();
        CountLabel.Text = $"{results.Count} match{(results.Count == 1 ? "" : "es")} for \u201C{term}\u201D";
        EmptyLabel.Text = "No matches";
    }

    private async void OnResultSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not SearchRow row)
        {
            return;
        }

        ResultsList.SelectedItem = null;
        await Navigation.PushAsync(new ComplexDetailPage(_bundle, row.Complex));
    }
}