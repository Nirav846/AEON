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
    private bool _showDayWorkouts = true;

    private string _selectedDayMuscle = Preferences.Default.Get(DayMusclePrefKey, DayWorkoutBrowseQuery.AllKey);
    private string _selectedProgramSport = Preferences.Default.Get(ProgramSportPrefKey, ProgramBrowseQuery.AllKey);
    private string _selectedProgramDays = Preferences.Default.Get(ProgramDaysPrefKey, ProgramBrowseQuery.AllKey);
    private readonly Dictionary<string, bool> _dayExpandedOverrides = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> _programExpandedOverrides = new(StringComparer.Ordinal);

    public ProgramsPage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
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
            FooterLabel.IsVisible = true;
            return;
        }

        Populate();
    }

    private void Populate()
    {
        var dayWorkouts = _bundle.Data!.DayWorkouts ?? new List<DayWorkout>();
        var programs = _bundle.Data!.Programs ?? new List<Program>();

        var dayOptions = DayWorkoutBrowseQuery.DropdownOptions(dayWorkouts, AppPrefs.Instance);
        _selectedDayMuscle = DayWorkoutBrowseQuery.NormalizeSelection(_selectedDayMuscle, dayOptions);

        var sportOptions = ProgramBrowseQuery.SportOptions(programs, AppPrefs.Instance);
        _selectedProgramSport = ProgramBrowseQuery.NormalizeSelection(_selectedProgramSport, sportOptions);
        var dayChipOptions = ProgramBrowseQuery.DayChipsForSport(programs, _selectedProgramSport, AppPrefs.Instance);
        _selectedProgramDays = ProgramBrowseQuery.NormalizeSelection(_selectedProgramDays, dayChipOptions);

        ApplySection();

        // Count only what the current Sports and roles settings show.
        var dayCount = dayWorkouts.Count(w => SportVisibility.IsDayWorkoutVisible(AppPrefs.Instance, w));
        var count = programs.Count(p => SportVisibility.IsProgramVisible(AppPrefs.Instance, p, p.Sport, p.Role));
        FooterLabel.Text = $"{dayCount} day workout{(dayCount == 1 ? "" : "s")} / {count} weekly program{(count == 1 ? "" : "s")}";
    }

    private void ApplySection()
    {
        var dayWorkouts = _bundle.Data?.DayWorkouts ?? new List<DayWorkout>();
        var programs = _bundle.Data?.Programs ?? new List<Program>();

        var dayOptions = DayWorkoutBrowseQuery.DropdownOptions(dayWorkouts, AppPrefs.Instance);
        _selectedDayMuscle = DayWorkoutBrowseQuery.NormalizeSelection(_selectedDayMuscle, dayOptions);

        var sportOptions = ProgramBrowseQuery.SportOptions(programs, AppPrefs.Instance);
        _selectedProgramSport = ProgramBrowseQuery.NormalizeSelection(_selectedProgramSport, sportOptions);
        var dayChipOptions = ProgramBrowseQuery.DayChipsForSport(programs, _selectedProgramSport, AppPrefs.Instance);
        _selectedProgramDays = ProgramBrowseQuery.NormalizeSelection(_selectedProgramDays, dayChipOptions);

        DayWorkoutsList.ItemsSource = DayWorkoutBrowseQuery.GroupsForSelection(dayWorkouts, _selectedDayMuscle, AppPrefs.Instance, _pins?.Pins, _dayExpandedOverrides);
        ProgramsList.ItemsSource = ProgramBrowseQuery.GroupsForSelection(programs, _selectedProgramSport, _selectedProgramDays, AppPrefs.Instance, _pins?.Pins, _programExpandedOverrides);

        DayWorkoutsList.IsVisible = _showDayWorkouts;
        ProgramsList.IsVisible = !_showDayWorkouts;
        var nothingShown = _showDayWorkouts
            ? !((System.Collections.IEnumerable)DayWorkoutsList.ItemsSource).Cast<object>().Any()
            : !((System.Collections.IEnumerable)ProgramsList.ItemsSource).Cast<object>().Any();
        EmptyLabel.IsVisible = nothingShown;
        EmptyLabel.Text = (_showDayWorkouts ? dayWorkouts.Count : programs.Count) > 0
            ? "Nothing to show. Check Settings > Sports and roles."
            : _showDayWorkouts ? "No day workouts yet" : "No programs yet";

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
            var options = DayWorkoutBrowseQuery.DropdownOptions(_bundle.Data.DayWorkouts ?? new List<DayWorkout>(), AppPrefs.Instance);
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

        var sportOptions = ProgramBrowseQuery.SportOptions(_bundle.Data.Programs ?? new List<Program>(), AppPrefs.Instance);
        var sportLabels = sportOptions.Select(o => $"{o.Label} ({o.Count})").ToArray();
        var sportChoice = await DisplayActionSheetAsync("Sport", "Cancel", null, sportLabels);
        if (string.IsNullOrWhiteSpace(sportChoice) || sportChoice == "Cancel") return;
        var sidx = Array.IndexOf(sportLabels, sportChoice);
        if (sidx < 0) return;
        _selectedProgramSport = sportOptions[sidx].Key;
        var dayOptions = ProgramBrowseQuery.DayChipsForSport(_bundle.Data.Programs ?? new List<Program>(), _selectedProgramSport, AppPrefs.Instance);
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
        // Show which of the two sections is open.
        ApplyChipTheme(DayWorkoutsTab, _showDayWorkouts);
        ApplyChipTheme(WeeklyProgramsTab, !_showDayWorkouts);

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

    private void OnDayWorkoutGroupTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not DayWorkoutGroup group) return;
        if (string.Equals(group.Header, GroupCollapse.PinnedHeader, StringComparison.Ordinal)) return;
        group.IsExpanded = !group.IsExpanded;
        _dayExpandedOverrides[group.Header] = group.IsExpanded;
        RefreshGroup(DayWorkoutsList);
    }

    private void OnProgramGroupTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not ProgramGroup group) return;
        if (string.Equals(group.Header, GroupCollapse.PinnedHeader, StringComparison.Ordinal)) return;
        group.IsExpanded = !group.IsExpanded;
        _programExpandedOverrides[group.Header] = group.IsExpanded;
        RefreshGroup(ProgramsList);
    }

    private static void RefreshGroup(CollectionView list)
    {
        // Re-assign ItemsSource to force grouped CollectionView to re-render header/items.
        // (IsGrouped CollectionView doesn't observe group item changes.)
        var source = list.ItemsSource;
        list.ItemsSource = null;
        list.ItemsSource = source;
    }

    private async void OnSearchClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SearchPage(_bundle));
    }

    private async void OnFavouritesClicked(object? sender, EventArgs e)
    {
        var services = Application.Current?.Handler?.MauiContext?.Services;
        await Navigation.PushAsync(new FavouritesPage(_bundle,
            services?.GetService<PinStore>() ?? new PinStore(FileSystem.AppDataDirectory),
            services?.GetService<WorkoutStore>() ?? new WorkoutStore()));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SettingsPage());
    }
}
