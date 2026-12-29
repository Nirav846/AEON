using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Maui.Controls;

namespace Aeon.App.Pages;

/// <summary>Searchable exercise reference with movement, category, level and equipment filters.</summary>
public sealed class LibraryPage : ContentPage
{
    private readonly List<LibraryExercise> _all;
    private readonly VerticalStackLayout _list = new() { Spacing = 0 };
    private readonly Label _count = new() { Margin = new Thickness(16, 4) };
    private readonly SearchBar _search = new() { Placeholder = "Search name, muscle or equipment" };
    private readonly Picker _movement;
    private readonly Picker _group;
    private readonly Picker _level;
    private readonly Picker _equipment;

    public LibraryPage(BundleService bundle)
    {
        Title = "Exercise library";
        _all = bundle.Data?.Care?.Library ?? new List<LibraryExercise>();
        _movement = Filter("Any movement", e => e.Movements);
        _group = Filter("Any category", e => new[] { e.Group });
        _level = Filter("Any level", e => new[] { e.Level });
        _equipment = Filter("Any equipment", e => e.Equipment);
        _search.TextChanged += (_, _) => Render();

        // Two filters per row, so the list starts higher up the screen.
        var pickers = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) },
            RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
        };
        pickers.Add(_movement, 0, 0);
        pickers.Add(_group, 1, 0);
        pickers.Add(_level, 0, 1);
        pickers.Add(_equipment, 1, 1);

        var filters = new VerticalStackLayout
        {
            Padding = new Thickness(16, 0),
            Children = { _search, pickers },
        };
        Content = new ScrollView
        {
            Content = new VerticalStackLayout { Children = { filters, _count, _list } },
        };
        Render();
    }

    private Picker Filter(string any, Func<LibraryExercise, IEnumerable<string>> pick)
    {
        var picker = new Picker { Title = any };
        picker.Items.Add(any);
        foreach (var choice in ExerciseLibrary.Choices(_all, pick)) picker.Items.Add(choice);
        picker.SelectedIndex = 0;
        picker.SelectedIndexChanged += (_, _) => Render();
        return picker;
    }

    private static string? Chosen(Picker picker)
        => picker.SelectedIndex > 0 ? picker.Items[picker.SelectedIndex] : null;

    private void Render()
    {
        // Pickers raise change events while the page is still being built.
        if (_movement is null || _group is null || _level is null || _equipment is null) return;

        var found = ExerciseLibrary.Filter(_all, _search.Text, Chosen(_movement), Chosen(_group),
            Chosen(_level), Chosen(_equipment));
        _count.Text = found.Count == 0 ? "Nothing matches. Clear a filter." : $"{found.Count} of {_all.Count} exercises";
        _list.Children.Clear();
        foreach (var exercise in found) _list.Children.Add(Card(exercise));
    }

    private View Card(LibraryExercise exercise)
    {
        var card = new Border
        {
            Style = (Style)Application.Current!.Resources["CardBorder"],
            Content = new VerticalStackLayout
            {
                Spacing = 4,
                Children =
                {
                    new Label { Text = exercise.Name, Style = (Style)Application.Current.Resources["CardTitle"] },
                    new Label { Text = exercise.Muscles, Style = (Style)Application.Current.Resources["CardSubtitle"] },
                    new Label
                    {
                        Text = $"{string.Join(", ", exercise.Movements)} - {exercise.Level}",
                        Style = (Style)Application.Current.Resources["CardAccent"],
                    },
                },
            },
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await Navigation.PushAsync(new LibraryDetailPage(exercise, _all));
        card.GestureRecognizers.Add(tap);
        return card;
    }
}
