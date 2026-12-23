using Aeon.App.Services;
using Aeon.Data;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class SearchPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly Aeon.Data.IPreferences _prefs;
    private GlobalSearchResult _result = GlobalSearchResult.Empty;
    private string _query = string.Empty;
    private readonly Dictionary<string, int> _caps = new(StringComparer.Ordinal);

    public SearchPage(BundleService bundle, Aeon.Data.IPreferences? prefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _prefs = prefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle.Data is null)
        {
            await _bundle.LoadAsync();
        }

        if (_bundle.Data is null)
        {
            CountLabel.Text = $"No data: {_bundle.Error}";
        }

        // Land in the field and open the keyboard.
        if (string.IsNullOrEmpty(SearchInput.Text))
        {
            Dispatcher.Dispatch(() => SearchInput.Focus());
        }
        else
        {
            Render();
        }
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        _query = e.NewTextValue?.Trim() ?? string.Empty;
        _caps.Clear();
        _result = GlobalSearch.Search(_bundle.Data, _query, _prefs, capPerGroup: 500);
        Render();
    }

    private void Render()
    {
        if (string.IsNullOrWhiteSpace(_query))
        {
            ResultsList.ItemsSource = Array.Empty<object>();
            CountLabel.Text = string.Empty;
            EmptyLabel.Text = "Type to search the database";
            return;
        }

        var rows = new List<object>();
        foreach (var group in _result.Groups)
        {
            var cap = _caps.TryGetValue(group.Kind, out var c) ? c : GlobalSearch.DefaultCapPerGroup;
            var visible = group.Items.Take(cap).ToList();
            rows.Add(new SearchGroupHeader(group.Label, group.TotalCount));
            foreach (var hit in visible)
            {
                rows.Add(new SearchHitRow(hit));
            }
            if (group.TotalCount > visible.Count)
            {
                rows.Add(new SearchShowAllRow(group.Kind, group.Label, group.TotalCount - visible.Count));
            }
        }

        ResultsList.ItemsSource = rows;
        CountLabel.Text = _result.TotalCount == 0
            ? "No matches"
            : $"{_result.TotalCount} result{(_result.TotalCount == 1 ? "" : "s")}";

        EmptyLabel.Text = "No matches. Try a different name, goal, muscle, or keyword.";
    }

    private async void OnResultSelected(object? sender, SelectionChangedEventArgs e)
    {
        var selected = e.CurrentSelection.FirstOrDefault();
        if (selected is null)
            return;

        ResultsList.SelectedItem = null;
        if (selected is SearchShowAllRow showAll)
        {
            _caps[showAll.Kind] = 500;
            Render();
            return;
        }

        if (selected is not SearchHitRow row)
            return;

        await OpenHitAsync(row.Hit);
    }

    private async Task OpenHitAsync(GlobalSearchHit hit)
    {
        if (_bundle.Data is null) return;
        switch (hit.Kind)
        {
            case GlobalSearchKind.Complex:
                if (hit.ComplexId is null) return;
                var (complex, _) = ComplexResolver.Resolve(_bundle.Data.Complexes ?? new List<Complex>(), _bundle.Data.ComplexRedirects, hit.ComplexId.Value);
                if (complex is null)
                {
                    await DisplayAlertAsync("No longer available", "This complex is no longer in the bundle.", "OK");
                    return;
                }
                await Navigation.PushAsync(new ComplexDetailPage(_bundle, complex));
                return;
            case GlobalSearchKind.Conditioning:
            {
                var protocol = (_bundle.Data.Conditioning ?? new List<ConditioningProtocol>()).FirstOrDefault(p => p.Id == hit.ConditioningId);
                if (protocol is null) { await Missing(); return; }
                await Navigation.PushAsync(new ProtocolDetailPage(_bundle, protocol));
                return;
            }
            case GlobalSearchKind.Program:
            {
                var program = (_bundle.Data.Programs ?? new List<Program>()).FirstOrDefault(p => p.Id == hit.ProgramId);
                if (program is null) { await Missing(); return; }
                await Navigation.PushAsync(new ProgramDetailPage(_bundle, program));
                return;
            }
            case GlobalSearchKind.DayWorkout:
            {
                var workout = (_bundle.Data.DayWorkouts ?? new List<DayWorkout>()).FirstOrDefault(w => w.Id == hit.DayWorkoutId);
                if (workout is null) { await Missing(); return; }
                await Navigation.PushAsync(new DayWorkoutDetailPage(workout));
                return;
            }
            case GlobalSearchKind.CareCard:
            {
                var card = (_bundle.Data.Care?.Cards ?? new List<CareCard>()).FirstOrDefault(c => string.Equals(c.CardId, hit.CareCardId, StringComparison.Ordinal));
                if (card is null) { await Missing(); return; }
                await Navigation.PushAsync(new CareCardDetailPage(_bundle, card));
                return;
            }
        }

        Task Missing() => DisplayAlertAsync("No longer available", "This item is no longer in the bundle.", "OK");
    }
}

public sealed record SearchGroupHeader(string Label, int Count)
{
    public string Text => $"{Label} ({Count})";
}

public sealed record SearchHitRow(GlobalSearchHit Hit)
{
    public string Title => Hit.Title;
    public string Subtitle => string.IsNullOrWhiteSpace(Hit.MatchedIn) ? Hit.Subtitle : $"{Hit.Subtitle} - matched {Hit.MatchedIn}";
}

public sealed record SearchShowAllRow(string Kind, string Label, int Remaining)
{
    public string Text => $"Show all {Label.ToLowerInvariant()} ({Remaining} more)";
}

public sealed class SearchRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? GroupTemplate { get; set; }
    public DataTemplate? HitTemplate { get; set; }
    public DataTemplate? ShowAllTemplate { get; set; }

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container)
    {
        return item switch
        {
            SearchGroupHeader => GroupTemplate!,
            SearchShowAllRow => ShowAllTemplate!,
            _ => HitTemplate!
        };
    }
}
