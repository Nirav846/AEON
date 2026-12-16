using Aeon.Data;
using Microsoft.Maui.ApplicationModel;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class DayWorkoutDetailPage : ContentPage
{
    private readonly DayWorkout _workout;

    public DayWorkoutDetailPage(DayWorkout workout)
    {
        InitializeComponent();
        _workout = workout;
        Title = workout.Name;
        Build();
    }

    private void Build()
    {
        Body.Clear();

        Body.Add(new Label { Text = _workout.Name, FontSize = 22, FontAttributes = FontAttributes.Bold });
        var chips = new Label { Text = _workout.MuscleGroup, FontSize = 13 };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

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

    private View BuildExerciseCard(DayWorkoutExercise ex, int number)
    {
        var stack = new VerticalStackLayout { Spacing = 3 };
        stack.Add(new Label
        {
            Text = $"{number}. {ex.Name}",
            Style = (Style)Application.Current!.Resources["CardTitle"],
            LineBreakMode = LineBreakMode.WordWrap,
        });
        stack.Add(new Label
        {
            Text = ex.Rx,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        });
        if (!string.IsNullOrWhiteSpace(ex.Rest))
        {
            var rest = new Label { Text = $"Rest: {ex.Rest}", FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(rest, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            stack.Add(rest);
        }
        if (!string.IsNullOrWhiteSpace(ex.Note))
        {
            var note = new Label { Text = ex.Note, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
            BindThemeColor(note, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            stack.Add(note);
        }

        return new Border { Style = (Style)Application.Current.Resources["CardBorder"], Content = stack };
    }

    private async void OnCopy(object? sender, EventArgs e)
    {
        var text = ClipboardTextFormatter.ForDayWorkout(_workout);
        await Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard.Default.SetTextAsync(text);
        await DisplayAlertAsync("Copied", "Workout copied to clipboard.", "OK");
    }
}
