using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class ProgramsPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private bool _showDayWorkouts = true;

    private static string _selectedDayChip = DayWorkoutBrowseQuery.AllKey;
    private static string _selectedProgramChip = ProgramBrowseQuery.AllKey;

    public ProgramsPage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        if (_bundle.Data is not null)
        {
            Populate();
            return;
        }

        Loading.IsVisible = Loading.IsRunning = true;
        await _bundle.LoadAsync();
        Loading.IsVisible = Loading.IsRunning = false;

        if (_bundle.Data is null)
        {
            FooterLabel.Text = $"No data: {_bundle.Error}";
            return;
        }

        Populate();
    }

    private void Populate()
    {
        var dayWorkouts = _bundle.Data!.DayWorkouts ?? new List<DayWorkout>();
        var programs = _bundle.Data!.Programs ?? new List<Program>();

        var dayChips = DayWorkoutBrowseQuery.Chips(dayWorkouts);
        var programChips = ProgramBrowseQuery.Chips(programs);

        _selectedDayChip = NormalizeSelection(_selectedDayChip, dayChips);
        _selectedProgramChip = NormalizeSelection(_selectedProgramChip, programChips);

        RenderChips();
        ApplySection();

        var dayCount = dayWorkouts.Count;
        var count = programs.Count;
        FooterLabel.Text = $"{dayCount} day workout{(dayCount == 1 ? "" : "s")} / {count} weekly program{(count == 1 ? "" : "s")}";
    }

    private void ApplySection()
    {
        var dayWorkouts = _bundle.Data?.DayWorkouts ?? new List<DayWorkout>();
        var programs = _bundle.Data?.Programs ?? new List<Program>();

        DayWorkoutsList.ItemsSource = DayWorkoutBrowseQuery.GroupsForSelection(dayWorkouts, _selectedDayChip, _pins?.Pins);
        ProgramsList.ItemsSource = ProgramBrowseQuery.GroupsForSelection(programs, _selectedProgramChip, _pins?.Pins);

        DayWorkoutsList.IsVisible = _showDayWorkouts;
        ProgramsList.IsVisible = !_showDayWorkouts;
        var dayCount = dayWorkouts.Count;
        var progCount = programs.Count;
        EmptyLabel.IsVisible = _showDayWorkouts ? dayCount == 0 : progCount == 0;
        EmptyLabel.Text = _showDayWorkouts ? "No day workouts yet" : "No programs yet";

        RenderChips();
    }

    private void RenderChips()
    {
        ChipRow.Children.Clear();
        if (_bundle.Data is null) return;

        var chips = _showDayWorkouts
            ? DayWorkoutBrowseQuery.Chips(_bundle.Data.DayWorkouts ?? new List<DayWorkout>())
            : ProgramBrowseQuery.Chips(_bundle.Data.Programs ?? new List<Program>());
        var selected = _showDayWorkouts ? _selectedDayChip : _selectedProgramChip;

        foreach (var chip in chips)
        {
            var isSelected = string.Equals(chip.Key, selected, StringComparison.Ordinal);
            var button = new Button
            {
                Text = $"{chip.Label} ({chip.Count})",
                Padding = new Thickness(12, 6),
                CornerRadius = 16,
                FontSize = 12,
                HeightRequest = 34,
                MinimumHeightRequest = 34,
                BorderWidth = 0,
            };
            ApplyChipTheme(button, isSelected);

            var key = chip.Key;
            button.Clicked += (_, _) => OnChipSelected(key);
            ChipRow.Children.Add(button);
        }
    }

    private void OnChipSelected(string key)
    {
        if (_showDayWorkouts)
            _selectedDayChip = key;
        else
            _selectedProgramChip = key;
        ApplySection();
    }

    private static string NormalizeSelection(string selected, IReadOnlyList<BrowseChip> chips)
    {
        if (chips.Any(c => string.Equals(c.Key, selected, StringComparison.Ordinal))) return selected;
        return chips.Count > 0 ? chips[0].Key : DayWorkoutBrowseQuery.AllKey;
    }

    private static void ApplyChipTheme(Button button, bool selected)
    {
        if (selected)
        {
            button.SetAppThemeColor(Button.BackgroundColorProperty, ResColor("Accent"), ResColor("AccentDark"));
            button.SetAppThemeColor(Button.TextColorProperty, ResColor("TextOnAccentLight"), ResColor("TextOnAccentDark"));
        }
        else
        {
            button.SetAppThemeColor(Button.BackgroundColorProperty, ResColor("SurfaceAltLight"), ResColor("SurfaceAltDark"));
            button.SetAppThemeColor(Button.TextColorProperty, ResColor("TextPrimaryLight"), ResColor("TextPrimaryDark"));
        }
    }

    private static Color ResColor(string key) => (Color)Application.Current!.Resources[key];

    private void OnShowDayWorkouts(object? sender, EventArgs e)
    {
        _showDayWorkouts = true;
        ApplySection();
    }

    private void OnShowWeeklyPrograms(object? sender, EventArgs e)
    {
        _showDayWorkouts = false;
        ApplySection();
    }

    private async void OnDayWorkoutSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not DayWorkoutRow row)
        {
            return;
        }
        DayWorkoutsList.SelectedItem = null;
        await Navigation.PushAsync(new DayWorkoutDetailPage(row.Workout));
    }

    private async void OnProgramSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ProgramRow row)
        {
            return;
        }

        ProgramsList.SelectedItem = null;
        await Navigation.PushAsync(new ProgramDetailPage(_bundle, row.Program));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SettingsPage());
    }
}
