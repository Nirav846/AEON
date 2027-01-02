using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class ComplexesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly string _sport;
    private readonly string _role;
    private readonly string _category;
    private List<IdeaRow> _rows = new();
    private string? _muscle;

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
        _rows = BrowseQuery.Ideas(_bundle.Data.Complexes, _sport, _role, _category, AppPrefs.Instance, _pins?.Pins, _bundle.Data.ComplexRedirects).ToList();
        ShowRows();
    }

    private void ShowRows()
    {
        var choices = MuscleGroups.Choices(_rows.Select(r => r.Complex.Muscles));
        if (_muscle is not null && !choices.Any(c => c.Group == _muscle)) _muscle = null;

        MuscleChips.Children.Clear();
        MuscleScroll.IsVisible = choices.Count > 0;
        if (choices.Count > 0)
        {
            AddChip($"All ({_rows.Count})", null);
            foreach (var (group, count) in choices) AddChip($"{group} ({count})", group);
        }

        IdeasList.ItemsSource = _muscle is null
            ? _rows
            : _rows.Where(r => MuscleGroups.For(r.Complex.Muscles).Contains(_muscle)).ToList();
    }

    private void AddChip(string text, string? group)
    {
        var chip = new Button { Text = text };
        var selected = _muscle == group;
        BindThemeColor(chip, Button.BackgroundColorProperty,
            selected ? "Accent" : "SurfaceAltLight", selected ? "AccentDark" : "SurfaceAltDark");
        BindThemeColor(chip, Button.TextColorProperty,
            selected ? "TextOnAccentLight" : "TextPrimaryLight", selected ? "TextOnAccentDark" : "TextPrimaryDark");
        chip.Clicked += (_, _) =>
        {
            _muscle = group;
            ShowRows();
        };
        MuscleChips.Children.Add(chip);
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