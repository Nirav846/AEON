using Aeon.App.Controls;
using Aeon.Data;
using Microsoft.Maui.Controls;

namespace Aeon.App.Pages;

/// <summary>One library exercise. Text can be long-pressed to copy.</summary>
public sealed class LibraryDetailPage : ContentPage
{
    public LibraryDetailPage(LibraryExercise exercise, IReadOnlyList<LibraryExercise> all)
    {
        Title = exercise.Name;
        var body = new VerticalStackLayout { Padding = new Thickness(0, 8) };

        body.Add(Section("How to", exercise.HowTo));
        body.Add(Section("Why use it", exercise.Why));
        body.Add(Section("Muscles worked", exercise.Muscles));
        body.Add(Section("Movements", string.Join(", ", exercise.Movements)));
        body.Add(Section("Level and equipment", $"{exercise.Level} - {string.Join(", ", exercise.Equipment)}"));
        Step(body, "Easier", exercise.Easier, all);
        Step(body, "Harder", exercise.Harder, all);

        Content = new ScrollView { Content = body };
    }

    private void Step(VerticalStackLayout body, string heading, string name, IReadOnlyList<LibraryExercise> all)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var target = ExerciseLibrary.Find(all, name);
        if (target is null)
        {
            body.Add(Section(heading, name));
            return;
        }

        var button = new Button { Text = $"{heading}: {target.Name}", Margin = new Thickness(16, 4) };
        button.Clicked += async (_, _) => await Navigation.PushAsync(new LibraryDetailPage(target, all));
        body.Add(button);
    }

    private static View Section(string heading, string text)
    {
        var value = new Label { Text = text };
        TextSelection.SetIsTextSelectable(value, true);
        return new Border
        {
            Style = (Style)Application.Current!.Resources["CardBorder"],
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = heading, Style = (Style)Application.Current.Resources["CardTitle"] },
                    value,
                },
            },
        };
    }
}
