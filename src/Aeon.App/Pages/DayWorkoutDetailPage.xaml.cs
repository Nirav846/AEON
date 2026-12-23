using Aeon.App.Controls;
using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Storage;
using static Aeon.App.Services.ThemeBindings;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class DayWorkoutDetailPage : ContentPage
{
    private const string SportPrefKey = "day_workout.detail_sport";

    private readonly PinStore? _pins;
    private readonly FlagStore? _flags;
    private readonly DayWorkout _workout;
    private readonly Aeon.Data.IPreferences _visibilityPrefs;
    private string _selectedSport = DayWorkoutSportNotes.AllKey;

    public DayWorkoutDetailPage(DayWorkout workout, Aeon.Data.IPreferences? visibilityPrefs = null)
    {
        InitializeComponent();
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _pins = services?.GetService<PinStore>();
        _flags = services?.GetService<FlagStore>();
        _visibilityPrefs = visibilityPrefs ?? services?.GetService<Aeon.Data.IPreferences>() ?? new PreferencesAdapter();
        _workout = workout;
        var sports = workout.Sports;
        if (sports is { Count: > 0 })
        {
            var saved = Preferences.Default.Get(SportPrefKey, DayWorkoutSportNotes.AllKey);
            var visibleOptions = SportVisibility.GetVisibleDayWorkoutSports(_visibilityPrefs, _workout).ToList();
            _selectedSport = visibleOptions.Contains(saved, StringComparer.Ordinal)
                ? saved
                : DayWorkoutSportNotes.AllKey;
        }
        Title = workout.Name;
        Build();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        UpdatePinIcon();
    }

    private void UpdatePinIcon()
    {
        var pinned = PinRules.IsDayWorkoutPinned(_pins?.Pins, _workout.Id);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleDayWorkoutAsync(_workout.Id, _workout.Name);
        UpdatePinIcon();
    }

    private async void OnFlag(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await FlagUi.SaveFlagAsync(this, _flags, "day_workout", _workout.Id, _workout.Name);
    }

    private void Build()
    {
        Body.Clear();

        Body.Add(new Label { Text = _workout.Name, FontSize = 22, FontAttributes = FontAttributes.Bold });
        var chips = new Label { Text = _workout.MuscleGroup, FontSize = 13 };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

        if (_workout.Sports is { Count: > 0 })
        {
            Body.Add(BuildSportChipRow());
        }

        var blocks = _workout.Blocks ?? new List<DayWorkoutBlock>();
        for (var bi = 0; bi < blocks.Count; bi++)
        {
            var block = blocks[bi];
            var heading = new Label
            {
                Text = (block.Type ?? string.Empty).ToUpperInvariant(),
                FontSize = 12,
                FontAttributes = FontAttributes.Bold,
                CharacterSpacing = 1.1,
                Margin = new Thickness(0, 10, 0, 0),
            };
            BindThemeColor(heading, Label.TextColorProperty, "AccentTextLight", "AccentDark");
            Body.Add(heading);

            var exercises = block.Exercises ?? new List<DayWorkoutExercise>();
            for (var i = 0; i < exercises.Count; i++)
            {
                Body.Add(BuildExerciseCard(exercises[i], i + 1));
            }
        }

        var footer = new Label
        {
            Text = ProgramDetailPage.SafetyText,
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap,
            Margin = new Thickness(0, 10, 0, 8),
        };
        BindThemeColor(footer, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(footer);
    }

    private View BuildSportChipRow()
    {
        var row = new HorizontalStackLayout { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        var allOptions = new List<string> { DayWorkoutSportNotes.AllKey };
        allOptions.AddRange(_workout.Sports!);
        // Filter out hidden sports
        var visibleOptions = SportVisibility.GetVisibleDayWorkoutSports(_visibilityPrefs, _workout);
        foreach (var option in allOptions.Where(o => visibleOptions.Contains(o)))
        {
            var button = new Button
            {
                Text = option,
                Padding = new Thickness(12, 6),
                CornerRadius = 16,
                FontSize = 12,
                HeightRequest = 34,
                MinimumHeightRequest = 34,
                BorderWidth = 0,
            };
            ApplyChipTheme(button, string.Equals(option, _selectedSport, StringComparison.Ordinal));
            var key = option;
            button.Clicked += (_, _) => OnSportChipSelected(key);
            row.Children.Add(button);
        }
        return row;
    }

    private void OnSportChipSelected(string key)
    {
        if (string.Equals(key, _selectedSport, StringComparison.Ordinal)) return;
        _selectedSport = key;
        Preferences.Default.Set(SportPrefKey, key);
        Build();
    }

    private static void ApplyChipTheme(Button button, bool selected)
    {
        if (selected)
        {
            BindThemeColor(button, Button.BackgroundColorProperty, "Accent", "AccentDark");
            BindThemeColor(button, Button.TextColorProperty, "TextOnAccentLight", "TextOnAccentDark");
        }
        else
        {
            BindThemeColor(button, Button.BackgroundColorProperty, "SurfaceAltLight", "SurfaceAltDark");
            BindThemeColor(button, Button.TextColorProperty, "TextPrimaryLight", "TextPrimaryDark");
        }
    }

    private View BuildExerciseCard(DayWorkoutExercise ex, int number)
    {
        var stack = new VerticalStackLayout { Spacing = 3 };
        var nameLabel = new Label
        {
            Text = $"{number}. {ex.Name}",
            Style = (Style)Application.Current!.Resources["CardTitle"],
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(nameLabel, true);
        stack.Add(nameLabel);

        var rxLabel = new Label
        {
            Text = ex.Rx,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(rxLabel, true);
        stack.Add(rxLabel);

        if (!string.IsNullOrWhiteSpace(ex.Rest))
        {
            var rest = new Label { Text = $"Rest: {ex.Rest}", FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(rest, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(rest, true);
            stack.Add(rest);
        }
        if (!string.IsNullOrWhiteSpace(ex.Note))
        {
            var note = new Label { Text = ex.Note, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(note, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(note, true);
            stack.Add(note);
        }
        if (_workout.Sports is { Count: > 0 })
        {
            foreach (var tweak in DayWorkoutSportNotes.TweakLines(ex, _selectedSport))
            {
                var line = new Label { Text = tweak, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
                BindThemeColor(line, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
                TextSelection.SetIsTextSelectable(line, true);
                stack.Add(line);
            }
        }

        return new Border { Style = (Style)Application.Current.Resources["CardBorder"], Content = stack };
    }

    private async void OnAddToWorkout(object? sender, EventArgs e)
    {
        var store = Application.Current?.Handler?.MauiContext?.Services?.GetService<WorkoutStore>();
        if (store is null) return;
        var workout = new Workout
        {
            Name = _workout.Name,
            Meta = _workout.MuscleGroup,
            Entries = new List<WorkoutEntry>()
        };

        var blocks = _workout.Blocks ?? new List<DayWorkoutBlock>();
        for (var bi = 0; bi < blocks.Count; bi++)
        {
            var block = blocks[bi];
            var exercises = block.Exercises ?? new List<DayWorkoutExercise>();
            for (var i = 0; i < exercises.Count; i++)
            {
                var ex = exercises[i];
                workout.Entries.Add(new WorkoutEntry
                {
                    RefType = WorkoutEntry.RefComplex,
                    RefId = 0, // day workout exercises don't map to a complex id
                    NameSnapshot = ex.Name,
                    Prescription = $"Rx: {ex.Rx}" + (!string.IsNullOrWhiteSpace(ex.Rest) ? $", Rest: {ex.Rest}" : "") + (!string.IsNullOrWhiteSpace(ex.Note) ? $", Note: {ex.Note}" : "")
                });
            }
        }

        await store.CreateAsync(workout.Name, workout.Meta);
        // The CreateAsync adds a workout with empty entries; we need to add the entries
        var created = store.Workouts.FirstOrDefault(w => w.Name == workout.Name && w.Meta == workout.Meta);
        if (created is not null)
        {
            created.Entries = workout.Entries;
            await store.ReplaceAllAsync(store.Workouts);
        }
        await DisplayAlertAsync("Copied", $"\"{_workout.Name}\" added to your workouts.", "OK");
    }

    private async void OnCopy(object? sender, EventArgs e)
    {
        var text = BuildShareText();
        await Clipboard.SetTextAsync(text);
        await DisplayAlertAsync("Copied", "Workout copied to clipboard.", "OK");
    }

    private string BuildShareText()
    {
        var lines = new List<string> { _workout.Name, _workout.MuscleGroup, "" };
        var blocks = _workout.Blocks ?? new List<DayWorkoutBlock>();
        for (var bi = 0; bi < blocks.Count; bi++)
        {
            var block = blocks[bi];
            lines.Add($"{(block.Type ?? string.Empty).ToUpperInvariant()}:");
            var exercises = block.Exercises ?? new List<DayWorkoutExercise>();
            for (var i = 0; i < exercises.Count; i++)
            {
                var ex = exercises[i];
                lines.Add($"  {i + 1}. {ex.Name} - {ex.Rx}");
                if (!string.IsNullOrWhiteSpace(ex.Rest))
                    lines.Add($"     Rest: {ex.Rest}");
                if (!string.IsNullOrWhiteSpace(ex.Note))
                    lines.Add($"     Note: {ex.Note}");
            }
            lines.Add("");
        }
        return string.Join("\n", lines);
    }

    private void BindPinImage(ToolbarItem item, bool pinned)
    {
        var light = pinned ? "pin_light.png" : "pin_outline_light.png";
        var dark = pinned ? "pin_dark.png" : "pin_outline_dark.png";
        ThemeBindings.BindThemeImage(item, ToolbarItem.IconImageSourceProperty, light, dark);
    }
}