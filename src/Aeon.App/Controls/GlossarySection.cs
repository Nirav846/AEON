using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Layouts;

namespace Aeon.App.Controls;

/// <summary>A "How to" card listing the exercises and terms a screen mentions.
/// Tapping a name shows its cue. It reads the labels already on the screen, so
/// detail pages need no per-record wiring.</summary>
public static class GlossarySection
{
    private const string Marker = "GlossarySection";

    public static void Show(Layout body)
    {
        for (var i = body.Children.Count - 1; i >= 0; i--)
        {
            if (body.Children[i] is Element { ClassId: Marker }) body.Children.RemoveAt(i);
        }

        var bundle = Application.Current?.Handler?.MauiContext?.Services?.GetService<BundleService>();
        var matches = GlossaryMatcher.Find(bundle?.Data?.Care?.Glossary, Texts(body));
        if (matches.Count == 0) return;

        var chips = new FlexLayout { Wrap = FlexWrap.Wrap };
        foreach (var entry in matches)
        {
            var chip = new Button { Text = entry.Name };
            chip.Clicked += async (_, _) =>
            {
                if (Shell.Current is not null)
                {
                    await Shell.Current.DisplayAlertAsync(entry.Name, entry.Cue, "Close");
                }
            };
            chips.Children.Add(new ContentView { Content = chip, Padding = new Thickness(0, 0, 8, 8) });
        }

        var stack = new VerticalStackLayout { Spacing = 8 };
        stack.Children.Add(new Label { Text = "How to", Style = (Style)Application.Current!.Resources["CardTitle"] });
        stack.Children.Add(chips);
        body.Children.Add(new Border
        {
            ClassId = Marker,
            Style = (Style)Application.Current.Resources["CardBorder"],
            Content = stack,
        });
    }

    private static IEnumerable<string> Texts(IVisualTreeElement element)
    {
        if (element is Label label)
        {
            var text = label.FormattedText?.ToString() ?? label.Text;
            if (!string.IsNullOrWhiteSpace(text)) yield return text;
        }

        foreach (var child in element.GetVisualChildren())
        {
            foreach (var text in Texts(child)) yield return text;
        }
    }
}
