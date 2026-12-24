using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.App.Controls;
using Aeon.Data;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Shapes;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class ProgramDetailPage : ContentPage
{
    internal static readonly Dictionary<int, int> SelectedWeekByProgram = new();

    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly FlagStore? _flags;
    private readonly Program _program;
    private int _selectedWeek = 1;

    public ProgramDetailPage(BundleService bundle, Program program)
    {
        InitializeComponent();
        _bundle = bundle;
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _pins = services?.GetService<PinStore>();
        _flags = services?.GetService<FlagStore>();
        _program = program;
        _selectedWeek = SelectedWeekByProgram.TryGetValue(program.Id, out var saved)
            ? ProgramWeekSelection.Normalize(saved, Math.Max(1, program.Weeks?.Count ?? 0))
            : 1;
        Title = program.Name;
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
        var all = _bundle.Data?.Programs;
        var pinned = PinRules.IsProgramPinned(_pins?.Pins, _program, all);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        ThemeBindings.BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleProgramAsync(_program, _bundle.Data?.Programs);
        UpdatePinIcon();
    }

    private async void OnFlag(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await FlagUi.SaveFlagAsync(this, _flags, "program", _program.Id, _program.Name);
    }

    private void Build()
    {
        Body.Clear();

        var nameLabel = new Label
        {
            Text = _program.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        TextSelection.SetIsTextSelectable(nameLabel, true);
        Body.Add(nameLabel);

        var chips = new Label
        {
            Text = $"{_program.Sport} · {_program.Role}",
            FontSize = 13,
        };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

        AddSection("Goals", string.Join(" · ", _program.Goals ?? new List<string>()));
        AddSection("Summary", _program.Summary);
        if (!string.IsNullOrWhiteSpace(_program.Progression))
        {
            AddSection("Progression", _program.Progression!);
        }

        AddWeekRules();
        AddWeekPicker();

        AddHeading("DAYS");
        var sessions = _program.Sessions ?? new List<ProgramSession>();
        for (var i = 0; i < sessions.Count; i++)
        {
            var index = i;
            var session = sessions[i];
            var stack = new VerticalStackLayout { Spacing = 3 };
            stack.Add(new Label { Text = $"Day {index + 1} · {session.Name}", Style = (Style)Application.Current!.Resources["CardTitle"] });
            if (!string.IsNullOrWhiteSpace(session.Focus))
            {
                stack.Add(new Label { Text = session.Focus, Style = (Style)Application.Current.Resources["CardSubtitle"] });
            }
            var count = session.Entries?.Count ?? 0;
            stack.Add(new Label { Text = $"{count} exercise{(count == 1 ? "" : "s")}", Style = (Style)Application.Current.Resources["CardSubtitle"] });

            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                }
            };
            grid.Add(stack);
            grid.Add(new Label { Text = "›", Style = (Style)Application.Current.Resources["CardChevron"] }, 1, 0);

            var card = new Border
            {
                Style = (Style)Application.Current.Resources["CardBorder"],
                Content = grid
            };
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await Navigation.PushAsync(new ProgramDayPage(_bundle, _program, index));
            card.GestureRecognizers.Add(tap);
            Body.Add(card);
        }

        var footer = new Label
        {
            Text = SafetyText,
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap,
            Margin = new Thickness(0, 10, 0, 8),
        };
        BindThemeColor(footer, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        TextSelection.SetIsTextSelectable(footer, true);
        Body.Add(footer);
    }

    internal const string SafetyText = "Programs are templates for people who already train. Warm up first, use a spotter or safety arms on heavy sets, stop if you feel sharp pain, dizziness or chest discomfort, and check with your doctor first if you have a medical condition.";

    private void AddHeading(string text)
    {
        var label = new Label
        {
            Text = text,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 10, 0, 0),
        };
        BindThemeColor(label, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        Body.Add(label);
    }

    private void AddSection(string title, string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var heading = new Label
        {
            Text = title.ToUpperInvariant(),
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 10, 0, 0),
        };
        BindThemeColor(heading, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        Body.Add(heading);

        var bodyLabel = new Label
        {
            Text = content,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(bodyLabel, true);
        Body.Add(bodyLabel);
    }

    private async void OnCopyProgram(object? sender, EventArgs e)
    {
        var choice = await DisplayActionSheetAsync("Copy program", "Cancel", null, "Copy to Workouts", "Copy to clipboard");
        if (string.Equals(choice, "Copy to clipboard", StringComparison.Ordinal))
        {
            var text = ClipboardTextFormatter.ForProgram(_program, _bundle.Data, _selectedWeek);
            await Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard.Default.SetTextAsync(text);
            await DisplayAlertAsync("Copied", "Program copied to clipboard.", "OK");
            return;
        }
        if (!string.Equals(choice, "Copy to Workouts", StringComparison.Ordinal))
        {
            return;
        }

        var store = ResolveStore();
        var plan = ProgramCopyPlan.ForProgram(_program, _bundle.Data, store.Workouts.Select(w => w.Name), _selectedWeek);
        var count = plan.Workouts.Count;
        if (count == 0)
        {
            await DisplayAlertAsync("Nothing to copy", "No sessions found in this program.", "OK");
            return;
        }

        var ok = await DisplayAlertAsync("Copy program", $"Copy {count} day{(count == 1 ? "" : "s")} to Workouts?", "Copy", "Cancel");
        if (!ok)
        {
            return;
        }

        try
        {
            foreach (var workout in plan.Workouts)
            {
                await CreateWorkoutFromPlanAsync(store, workout);
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
            return;
        }

        var message = $"Copied {count} workout{(count == 1 ? "" : "s")} to Workouts.";
        if (plan.SkippedCount > 0)
        {
            message += $" {plan.SkippedCount} entr{(plan.SkippedCount == 1 ? "y was" : "ies were")} skipped because they are not in the current bundle.";
        }
        var open = await DisplayAlertAsync("Copied", message, "Open Workouts", "Stay");
        if (open)
        {
            await WorkoutsPage.OpenAsync(Navigation);
        }
    }

    internal static async Task CreateWorkoutFromPlanAsync(WorkoutStore store, WorkoutPlan plan)
    {
        var workout = await store.CreateAsync(plan.Name, plan.Meta);
        foreach (var entry in plan.Entries)
        {
            var kind = string.Equals(entry.Kind, "complex", StringComparison.Ordinal)
                ? WorkoutEntry.RefComplex
                : string.Equals(entry.Kind, "exercise", StringComparison.Ordinal)
                    ? WorkoutEntry.RefExercise
                    : WorkoutEntry.RefConditioning;
            await store.AddEntryAsync(workout, new WorkoutEntry
            {
                RefType = kind,
                RefId = kind == WorkoutEntry.RefExercise ? 0 : entry.RefId,
                NameSnapshot = entry.NameSnapshot,
                Prescription = entry.Rx
            });
        }
    }

    private void AddWeekRules()
    {
        var rules = _program.WeekRules?.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        if (rules is null || rules.Count == 0) return;

        var details = new VerticalStackLayout { Spacing = 4, IsVisible = false, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var rule in rules)
        {
            var label = new Label { Text = $"• {rule.Trim()}", FontSize = 14, LineBreakMode = LineBreakMode.WordWrap };
            TextSelection.SetIsTextSelectable(label, true);
            details.Add(label);
        }

        var toggle = new Button
        {
            Text = "Week rules ▸",
            FontSize = 13,
            Padding = new Thickness(10, 6),
            HorizontalOptions = LayoutOptions.Start,
            BackgroundColor = new Microsoft.Maui.Graphics.Color(0, 0, 0, 0),
        };
        BindThemeColor(toggle, Button.TextColorProperty, "AccentTextLight", "AccentDark");
        toggle.Clicked += (_, _) =>
        {
            details.IsVisible = !details.IsVisible;
            toggle.Text = details.IsVisible ? "Week rules ▾" : "Week rules ▸";
        };

        Body.Add(toggle);
        Body.Add(details);
    }

    private void AddWeekPicker()
    {
        var weeks = _program.Weeks;
        if (weeks is null || weeks.Count == 0) return;

        AddHeading("WEEK");
        var row = new FlexLayout { Direction = Microsoft.Maui.Layouts.FlexDirection.Row, Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        foreach (var week in weeks)
        {
            var w = week.Week;
            var label = string.IsNullOrWhiteSpace(week.Label) ? $"Wk {w}" : $"Wk {w} {week.Label.Trim()}";
            var btn = new Button
            {
                Text = label,
                FontSize = 12,
                Padding = new Thickness(10, 6),
                Margin = new Thickness(0, 4, 8, 0),
                CornerRadius = 14,
            };
            StyleWeekButton(btn, w == _selectedWeek);
            btn.Clicked += (_, _) =>
            {
                _selectedWeek = w;
                SelectedWeekByProgram[_program.Id] = w;
                Build();
            };
            row.Add(btn);
        }
        Body.Add(row);
    }

    private void StyleWeekButton(Button btn, bool selected)
    {
        if (selected)
        {
            BindThemeColor(btn, Button.BackgroundColorProperty, "Accent", "AccentDark");
            BindThemeColor(btn, Button.TextColorProperty, "TextOnAccentLight", "TextOnAccentDark");
            btn.BorderWidth = 0;
        }
        else
        {
            btn.BackgroundColor = new Microsoft.Maui.Graphics.Color(0, 0, 0, 0);
            BindThemeColor(btn, Button.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            btn.BorderWidth = 1;
            BindThemeColor(btn, Button.BorderColorProperty, "BorderLight", "BorderDark");
        }
    }

    internal static WorkoutStore ResolveStore()
        => Application.Current?.Handler?.MauiContext?.Services.GetService<WorkoutStore>()
            ?? throw new InvalidOperationException("WorkoutStore is not registered");
}
