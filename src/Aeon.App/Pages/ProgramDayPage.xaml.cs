using Aeon.App.Models;

using Aeon.App.Services;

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

    }



    private ProgramSession? GetSession()

    {

        var sessions = _program.Sessions ?? new List<ProgramSession>();

        return _sessionIndex >= 0 && _sessionIndex < sessions.Count ? sessions[_sessionIndex] : null;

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

        dayLabel.ApplySecondary();

        Body.Add(dayLabel);



        Body.Add(new Label

        {

            Text = session.Name,

            FontSize = 22,

            FontAttributes = FontAttributes.Bold,

        });



        if (!string.IsNullOrWhiteSpace(session.Focus))

        {

            var focus = new Label

            {

                Text = session.Focus,

                FontSize = 14,

                LineBreakMode = LineBreakMode.WordWrap,

            };

            BindThemeColor(focus, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");

            Body.Add(focus);

        }



        var entries = session.Entries ?? new List<ProgramEntry>();

        for (var i = 0; i < entries.Count; i++)

        {

            Body.Add(BuildEntryCard(entries[i], i + 1));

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



    private View BuildEntryCard(ProgramEntry entry, int number)

    {

        var resolved = ProgramEntryResolver.Resolve(_bundle.Data, entry);

        var stack = new VerticalStackLayout { Spacing = 3 };



        stack.Add(new Label

        {

            Text = $"{number}. {resolved.Name}",

            Style = (Style)Application.Current!.Resources["CardTitle"],

            LineBreakMode = LineBreakMode.WordWrap,

        });



        var meta = new Label

        {

            Text = resolved.Meta,

            Style = (Style)Application.Current.Resources["CardSubtitle"],

            LineBreakMode = LineBreakMode.WordWrap,

        };

        stack.Add(meta);



        var kindText = string.Equals(resolved.Kind, "conditioning", StringComparison.Ordinal) ? "Conditioning" : "Complex";

        var kindLabel = new Label

        {

            Text = kindText,

            Style = (Style)Application.Current.Resources["CardAccent"],

        };

        stack.Add(kindLabel);



        stack.Add(new Label

        {

            Text = resolved.Rx,

            FontSize = 15,

            LineBreakMode = LineBreakMode.WordWrap,

        });



        if (!string.IsNullOrWhiteSpace(resolved.Note))

        {

            var note = new Label

            {

                Text = resolved.Note,

                FontSize = 13,

                LineBreakMode = LineBreakMode.WordWrap,

            };

            BindThemeColor(note, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");

            stack.Add(note);

        }



        var card = new Border

        {

            Style = (Style)Application.Current.Resources["CardBorder"],

            Content = stack

        };



        if (resolved.Found)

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
            var text = ClipboardTextFormatter.ForProgramDay(_program, session, _bundle.Data);
            await Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard.Default.SetTextAsync(text);
            await DisplayAlertAsync("Copied", "Day copied to clipboard.", "OK");
            return;
        }
        if (!string.Equals(choice, "Copy to Workouts", StringComparison.Ordinal))
        {
            return;
        }

        var store = ProgramDetailPage.ResolveStore();

        var plan = ProgramCopyPlan.ForSession(_program, _sessionIndex, _bundle.Data, store.Workouts.Select(w => w.Name));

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

            await Shell.Current.GoToAsync("//workouts");

        }

    }

}



static class LabelThemeExtensions

{

    public static Label ApplySecondary(this Label label)

    {

        ThemeBindings.BindThemeColor(label, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");

        return label;

    }

}

