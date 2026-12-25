using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.App.Controls;
using Aeon.Data;
using Microsoft.Maui.ApplicationModel;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class ProgramDayPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly Program _program;
    private readonly int _sessionIndex;

    public ProgramDayPage(BundleService bundle, Program program, int sessionIndex)
    {
        InitializeComponent();
        _bundle = bundle;
        _program = program;
        _sessionIndex = sessionIndex;

        var session = GetSession();
        Title = session?.Name ?? "Day";
        Build();
        GlossarySection.Show(Body);
    }

    private ProgramSession? GetSession()
    {
        var sessions = _program.Sessions ?? new List<ProgramSession>();
        return _sessionIndex >= 0 && _sessionIndex < sessions.Count ? sessions[_sessionIndex] : null;
    }

    private int SelectedWeek()
    {
        var saved = ProgramDetailPage.SelectedWeekByProgram.TryGetValue(_program.Id, out var w) ? w : 1;
        return ProgramWeekSelection.Normalize(saved, Math.Max(1, _program.Weeks?.Count ?? 0));
    }

    private void Build()
    {
        Body.Clear();
        var session = GetSession();
        var total = _program.Sessions?.Count ?? 0;
        if (session is null)
        {
            Body.Add(new Label { Text = "Session not found.", FontSize = 15 });
            return;
        }

        var dayLabel = new Label
        {
            Text = $"Day {_sessionIndex + 1} of {total}",
            FontSize = 13,
        };
        BindThemeColor(dayLabel, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        TextSelection.SetIsTextSelectable(dayLabel, true);
        Body.Add(dayLabel);

        var nameLabel = new Label
        {
            Text = session.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        TextSelection.SetIsTextSelectable(nameLabel, true);
        Body.Add(nameLabel);

        if (!string.IsNullOrWhiteSpace(session.Focus))
        {
            var focusLabel = new Label
            {
                Text = session.Focus,
                FontSize = 15,
                LineBreakMode = LineBreakMode.WordWrap,
            };
            TextSelection.SetIsTextSelectable(focusLabel, true);
            Body.Add(focusLabel);
        }

        if (session.DurationMin.HasValue)
        {
            var dur = new Label { Text = $"Duration: {session.DurationMin.Value} min", FontSize = 13 };
            BindThemeColor(dur, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(dur, true);
            Body.Add(dur);
        }

        if ((_program.Weeks?.Count ?? 0) > 0)
        {
            var wk = new Label { Text = ProgramWeekSelection.Label(_program, SelectedWeek()), FontSize = 13 };
            BindThemeColor(wk, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(wk, true);
            Body.Add(wk);
        }

        var copyLabel = new Label
        {
            Text = "Copy to Workouts to make this editable.",
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap,
            Margin = new Thickness(0, 4, 0, 4),
        };
        TextSelection.SetIsTextSelectable(copyLabel, true);
        Body.Add(copyLabel);

        string? currentSection = null;
        for (var i = 0; i < (session.Entries?.Count ?? 0); i++)
        {
            var entry = session.Entries![i];
            var section = (entry.Section ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(section) && !string.Equals(section, currentSection, StringComparison.Ordinal))
            {
                var heading = new Label
                {
                    Text = section.ToUpperInvariant(),
                    FontSize = 12,
                    FontAttributes = FontAttributes.Bold,
                    CharacterSpacing = 1.1,
                    Margin = new Thickness(0, 10, 0, 0),
                };
                BindThemeColor(heading, Label.TextColorProperty, "AccentTextLight", "AccentDark");
                Body.Add(heading);
                currentSection = section;
            }

            var resolved = ProgramEntryResolver.Resolve(_bundle.Data, entry, _program, SelectedWeek());
            Body.Add(BuildEntryCard(i + 1, resolved));
        }
    }

    private View BuildEntryCard(int index, ResolvedProgramEntry resolved)
    {
        var stack = new VerticalStackLayout { Spacing = 3 };
        var nameLabel = new Label
        {
            Text = $"{index}. {resolved.Name}",
            Style = (Style)Application.Current!.Resources["CardTitle"],
        };
        TextSelection.SetIsTextSelectable(nameLabel, true);
        stack.Add(nameLabel);

        if (!string.IsNullOrWhiteSpace(resolved.Meta))
        {
            var metaLabel = new Label { Text = resolved.Meta, Style = (Style)Application.Current.Resources["CardSubtitle"] };
            TextSelection.SetIsTextSelectable(metaLabel, true);
            stack.Add(metaLabel);
        }

        var rx = new Label
        {
            Text = $"Rx: {resolved.Rx}",
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        BindThemeColor(rx, Label.TextColorProperty, "TextPrimaryLight", "TextPrimaryDark");
        TextSelection.SetIsTextSelectable(rx, true);
        stack.Add(rx);

        if (!string.IsNullOrWhiteSpace(resolved.Rest))
        {
            var rest = new Label { Text = $"Rest: {resolved.Rest}", FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(rest, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(rest, true);
            stack.Add(rest);
        }

        if (!string.IsNullOrWhiteSpace(resolved.Note))
        {
            var note = new Label { Text = $"Note: {resolved.Note}", FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(note, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(note, true);
            stack.Add(note);
        }

        if (resolved.Redirected)
        {
            var badge = new Label { Text = "Updated", FontSize = 11, FontAttributes = FontAttributes.Italic };
            BindThemeColor(badge, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(badge, true);
            stack.Add(badge);
        }

        if (!resolved.Found)
        {
            var missing = new Label { Text = "Not in the current bundle", FontSize = 12, FontAttributes = FontAttributes.Italic };
            BindThemeColor(missing, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(missing, true);
            stack.Add(missing);
        }

        var canOpen = resolved.Found && (resolved.Complex is not null || resolved.Protocol is not null);
        var card = new Border
        {
            Style = (Style)Application.Current.Resources["CardBorder"],
            Content = stack
        };

        if (canOpen)
        {
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await OpenResolvedAsync(resolved);
            card.GestureRecognizers.Add(tap);
        }

        return card;
    }

    private async Task OpenResolvedAsync(ResolvedProgramEntry resolved)
    {
        if (string.Equals(resolved.Kind, "complex", StringComparison.Ordinal) && resolved.Complex is not null)
        {
            await Navigation.PushAsync(new ComplexDetailPage(_bundle, resolved.Complex));
            return;
        }

        if (string.Equals(resolved.Kind, "conditioning", StringComparison.Ordinal) && resolved.Protocol is not null)
        {
            await Navigation.PushAsync(new ProtocolDetailPage(_bundle, resolved.Protocol));
        }
    }

    private async void OnCopyDay(object? sender, EventArgs e)
    {
        var session = GetSession();
        if (session is null)
        {
            await DisplayAlertAsync("Nothing to copy", "This day could not be copied.", "OK");
            return;
        }

        var choice = await DisplayActionSheetAsync("Copy day", "Cancel", null, "Copy to Workouts", "Copy to clipboard");
        if (string.Equals(choice, "Copy to clipboard", StringComparison.Ordinal))
        {
            var text = ClipboardTextFormatter.ForProgramDay(_program, session, _bundle.Data, SelectedWeek());
            await Clipboard.Default.SetTextAsync(text);
            await DisplayAlertAsync("Copied", "Day copied to clipboard.", "OK");
            return;
        }
        if (!string.Equals(choice, "Copy to Workouts", StringComparison.Ordinal))
        {
            return;
        }

        var store = ProgramDetailPage.ResolveStore();
        var plan = ProgramCopyPlan.ForSession(_program, _sessionIndex, _bundle.Data, store.Workouts.Select(w => w.Name), SelectedWeek());
        var workoutPlan = plan.Workouts.FirstOrDefault();
        if (workoutPlan is null)
        {
            await DisplayAlertAsync("Nothing to copy", "This day could not be copied.", "OK");
            return;
        }

        var ok = await DisplayAlertAsync("Copy day", $"Copy 1 day to Workouts?", "Copy", "Cancel");
        if (!ok)
        {
            return;
        }

        try
        {
            await ProgramDetailPage.CreateWorkoutFromPlanAsync(store, workoutPlan);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
            return;
        }

        var message = "Copied 1 workout to Workouts.";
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
}
