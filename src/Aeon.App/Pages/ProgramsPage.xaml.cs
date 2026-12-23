using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace Aeon.App.Pages;

public partial class ProgramsPage : ContentPage
{
    private const string DayMusclePrefKey = "programs.day_workout_muscle_group";
    private const string ProgramSportPrefKey = "programs.weekly_sport";
    private const string ProgramDaysPrefKey = "programs.weekly_days";

    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly Aeon.Data.IPreferences _visibilityPrefs;
    private bool _showDayWorkouts = true;

    private string _selectedDayMuscle;
    private string _selectedProgramSport;
    private string _selectedProgramDays;
    private readonly Dictionary<string, bool> _dayExpandedOverrides = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _programExpandedOverrides = new(StringComparer.Ordinal);

    public ProgramsPage(BundleService bundle, Aeon.Data.IPreferences? visibilityPrefs = null)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        _visibilityPrefs = visibilityPrefs ?? Application.Current?.Handler?.MauiContext?.Services?.GetService<Aeon.Data.IPreferences>() ?? new Aeon.App.Services.PreferencesAdapter();

        _selectedDayMuscle = Preferences.Default.Get(DayMusclePrefKey, DayWorkoutBrowseQuery.AllKey);
        _selectedProgramSport = Preferences.Default.Get(ProgramSportPrefKey, ProgramBrowseQuery.AllKey);
        _selectedProgramDays = Preferences.Default.Get(ProgramDaysPrefKey, ProgramBrowseQuery.AllKey);

        ThemeBindings.BindThemeImage(SearchItem, ToolbarItem.IconImageSourceProperty, "search_light.png", "search_dark.png");
        ThemeBindings.BindThemeImage(FavouritesItem, ToolbarItem.IconImageSourceProperty, "pin_outline_light.png", "pin_outline_dark.png");
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
        ApplyFilterTheme();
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

        var dayOptions = DayWorkoutBrowseQuery.Chips(dayWorkouts, _visibilityPrefs);
        _selectedDayMuscle = DayWorkoutBrowseQuery.NormalizeSelection(_selectedDayMuscle, dayOptions);

        var sportOptions = ProgramBrowseQuery.SportOptions(programs, _visibilityPrefs);
        _selectedProgramSport = ProgramBrowseQuery.NormalizeSelection(_selectedProgramSport, sportOptions);
        var dayChipOptions = ProgramBrowseQuery.DayChipsForSport(programs, _selectedProgramSport, _visibilityPrefs);
        _selectedProgramDays = ProgramBrowseQuery.NormalizeSelection(_selectedProgramDays, dayChipOptions);

        ApplySection();

        var dayCount = dayWorkouts.Count;
        var count = programs.Count;
        FooterLabel.Text = $"{dayCount} day workout{(dayCount == 1 ? "" : "s")} / {count} weekly program{(count == 1 ? "" : "s")}";
    }

    private void ApplySection()
    {
        var dayWorkouts = _bundle.Data?.DayWorkouts ?? new List<DayWorkout>();
        var programs = _bundle.Data?.Programs ?? new List<Program>();

        var dayOptions = DayWorkoutBrowseQuery.Chips(dayWorkouts, _visibilityPrefs);
        _selectedDayMuscle = DayWorkoutBrowseQuery.NormalizeSelection(_selectedDayMuscle, dayOptions);

        var sportOptions = ProgramBrowseQuery.SportOptions(programs, _visibilityPrefs);
        _selectedProgramSport = ProgramBrowseQuery.NormalizeSelection(_selectedProgramSport, sportOptions);
        var dayChipOptions = ProgramBrowseQuery.DayChipsForSport(programs, _selectedProgramSport, _visibilityPrefs);
        _selectedProgramDays = ProgramBrowseQuery.NormalizeSelection(_selectedProgramDays, dayChipOptions);

        DayWorkoutsList.ItemsSource = DayWorkoutBrowseQuery.GroupsForSelection(dayWorkouts, _selectedDayMuscle, _visibilityPrefs, _pins?.Pins, _dayExpandedOverrides);
        ProgramsList.ItemsSource = ProgramBrowseQuery.GroupsForSelection(programs, _selectedProgramSport, _selectedProgramDays, _visibilityPrefs, _pins?.Pins, _programExpandedOverrides);

        DayWorkoutsList.IsVisible = _showDayWorkouts;
        ProgramsList.IsVisible = !_showDayWorkouts;
        EmptyLabel.IsVisible = _showDayWorkouts ? dayWorkouts.Count == 0 : programs.Count == 0;
        EmptyLabel.Text = _showDayWorkouts ? "No day workouts yet" : "No programs yet";

        RenderFilters(dayOptions, sportOptions, dayChipOptions);
        SavePrefs();
    }

    private void RenderFilters(IReadOnlyList<BrowseChip> dayOptions, IReadOnlyList<BrowseChip> sportOptions, IReadOnlyList<BrowseChip> dayChipOptions)
    {
        ApplyFilterTheme();
        if (_showDayWorkouts)
        {
            FilterDropdownButton.Text = DayWorkoutBrowseQuery.DropdownButtonLabel(_selectedDayMuscle, dayOptions);
            DayChipScroll.IsVisible = false;
            DayChipRow.Children.Clear();
            return;
        }

        FilterDropdownButton.Text = ProgramBrowseQuery.SportDropdownLabel(_selectedProgramSport, sportOptions);
        DayChipRow.Children.Clear();

        var showDayChips = dayChipOptions.Count > 2; // All + 1 value = only one real value
        DayChipScroll.IsVisible = showDayChips;
        if (!showDayChips) return;

        foreach (var chip in dayChipOptions)
        {
            var isSelected = string.Equals(chip.Key, _selectedProgramDays, StringComparison.Ordinal);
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
            button.Clicked += (_, _) => OnDayChipSelected(key);
            DayChipRow.Children.Add(button);
        }
    }

    private async void OnFilterDropdownClicked(object? sender, EventArgs e)
    {
        if (_bundle.Data is null) return;

        if (_showDayWorkouts)
        {
            var options = DayWorkoutBrowseQuery.Chips(_bundle.Data.DayWorkouts ?? new List<DayWorkout>(), _visibilityPrefs);
            var labels = options.Select(o => $"{o.Label} ({o.Count})").ToArray();
            var choice = await DisplayActionSheetAsync("Group", "Cancel", null, labels);
            if (string.IsNullOrWhiteSpace(choice) || choice == "Cancel") return;
            var idx = Array.IndexOf(labels, choice);
            if (idx < 0) return;
            _selectedDayMuscle = options[idx].Key;
            _dayExpandedOverrides.Clear();
            ApplySection();
            return;
        }

        var sportOptions = ProgramBrowseQuery.SportOptions(_bundle.Data.Programs ?? new List<Program>(), _visibilityPrefs);
        var sportLabels = sportOptions.Select(o => $"{o.Label} ({o.Count})").ToArray();
        var sportChoice = await DisplayActionSheetAsync("Sport", "Cancel", null, sportLabels);
        if (string.IsNullOrWhiteSpace(sportChoice) || sportChoice == "Cancel") return;
        var sidx = Array.IndexOf(sportLabels, sportChoice);
        if (sidx < 0) return;
        _selectedProgramSport = sportOptions[sidx].Key;
        var dayOptions = ProgramBrowseQuery.DayChipsForSport(_bundle.Data.Programs ?? new List<Program>(), _selectedProgramSport, _visibilityPrefs);
        _selectedProgramDays = ProgramBrowseQuery.NormalizeSelection(_selectedProgramDays, dayOptions);
        _programExpandedOverrides.Clear();
        ApplySection();
    }

    private void OnDayChipSelected(string key)
    {
        _selectedProgramDays = key;
        _programExpandedOverrides.Clear();
        ApplySection();
    }

    private void SavePrefs()
    {
        Preferences.Default.Set(DayMusclePrefKey, _selectedDayMuscle);
        Preferences.Default.Set(ProgramSportPrefKey, _selectedProgramSport);
        Preferences.Default.Set(ProgramDaysPrefKey, _selectedProgramDays);
    }

    private void ApplyFilterTheme()
    {
        FilterDropdownButton.SetAppThemeColor(Button.BackgroundColorProperty, ResColor("SurfaceAltLight"), ResColor("SurfaceAltDark"));
        FilterDropdownButton.SetAppThemeColor(Button.TextColorProperty, ResColor("TextPrimaryLight"), ResColor("TextPrimaryDark"));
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

    private static Color ResColor(string key)
        => (Color)Application.Current!.Resources[key];

    // Toolbar handlers
    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SearchPage(_bundle, _visibilityPrefs));
    }

    private async void OnFavouritesClicked(object? sender, EventArgs e)
    {
        var services = Application.Current?.Handler?.MauiContext?.Services;
        await Navigation.PushAsync(new FavouritesPage(_bundle,
            services?.GetService<PinStore>() ?? new PinStore(FileSystem.AppDataDirectory),
            services?.GetService<FlagStore>() ?? new FlagStore(FileSystem.AppDataDirectory),
            _visibilityPrefs));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SettingsPage(_bundle));
    }

    // Tab handlers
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

    // Selection handlers
    private async void OnDayWorkoutSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not DayWorkoutRow row) return;
        ((CollectionView)sender!).SelectedItem = null;
        await Navigation.PushAsync(new DayWorkoutDetailPage(row.Workout, _visibilityPrefs));
    }

    private void OnDayWorkoutGroupTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Grid grid && grid.BindingContext is DayWorkoutGroup group)
        {
            group.IsExpanded = !group.IsExpanded;
            _dayExpandedOverrides[group.DisplayHeader] = group.IsExpanded;
            ApplySection();
        }
    }

    private async void OnProgramSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ProgramRow row) return;
        ((CollectionView)sender!).SelectedItem = null;
        await Navigation.PushAsync(new ProgramDetailPage(_bundle, row.Program, _visibilityPrefs));
    }

    private void OnProgramGroupTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Grid grid && grid.BindingContext is ProgramGroup group)
        {
            group.IsExpanded = !group.IsExpanded;
            _programExpandedOverrides[group.DisplayHeader] = group.IsExpanded;
            ApplySection();
        }
    }
}