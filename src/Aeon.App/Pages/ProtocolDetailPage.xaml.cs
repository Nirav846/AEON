using Aeon.App.Models;
using Aeon.App.Services;
using Microsoft.Maui.Controls;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class ProtocolDetailPage : ContentPage
{
    /// <summary>Theme-aware semantic colors resolved from the app resource dictionary.
    /// Keys are lint-checked by ThemeLintTests; missing key means a broken resource dictionary.</summary>
    private static Color ThemeColor(string key)
        => Application.Current?.Resources.TryGetValue(key, out var v) == true && v is Color c
            ? c
            : throw new InvalidOperationException($"Missing color resource '{key}'.");

    private static void BindThemeColor(BindableObject target, BindableProperty property, string lightKey, string darkKey)
        => target.SetAppThemeColor(property, ThemeColor(lightKey), ThemeColor(darkKey));

    private static void BindThemeBrush(BindableObject target, BindableProperty property, string lightKey, string darkKey)
        => target.SetBinding(property, new AppThemeBinding
        {
            Light = new SolidColorBrush(ThemeColor(lightKey)),
            Dark = new SolidColorBrush(ThemeColor(darkKey))
        });

    private readonly BundleService _bundle;
    private readonly ConditioningProtocol _protocol;

    public ProtocolDetailPage(BundleService bundle, ConditioningProtocol protocol)
    {
        InitializeComponent();
        _bundle = bundle;
        _protocol = protocol;
        Title = protocol.Name;
        Build();
    }

    private void Build()
    {
        Body.Add(new Label
        {
            Text = _protocol.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        });

        var chips = new Label
        {
            Text = $"{_protocol.Sport} · {_protocol.Modality}",
            FontSize = 13,
        };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

        AddSection("Work : rest", _protocol.WorkToRest);

        // Targets are printed as raw strings with no unit label. The unit depends on
        // the modality - pace km/h, watts, seconds, grade, load or a belt
        // instruction - so a fixed label would be wrong for most of them.
        var male = ProtocolRow.Clean(_protocol.MaleTarget);
        var female = ProtocolRow.Clean(_protocol.FemaleTarget);

        Body.Add(Header("Male target"));
        Body.Add(Value(male));
        Body.Add(Header("Female target"));
        Body.Add(Value(female));
    }

    private void AddSection(string header, string body)
    {
        Body.Add(Header(header));
        Body.Add(new Label
        {
            Text = body,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        });
    }

    private static Label Header(string text)
    {
        var label = new Label
        {
            Text = text,
            // Uppercase, letter-spaced and accent-coloured so each field reads as its
            // own section. Matches ComplexDetailPage so the two detail views share one
            // hierarchy: name > section header > value.
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
        };
        BindThemeColor(label, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        return label;
    }

    /// <summary>
    /// A missing target and an explicit "-" marker both mean "no target set", and
    /// are shown as prose. Printing a bare hyphen would read to a coach like a data
    /// error rather than a deliberate marker.
    /// </summary>
    private static Label Value(string? raw)
    {
        var label = new Label
        {
            Text = raw is null ? "No target set" : raw,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        if (raw is null)
            BindThemeColor(label, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        else
            BindThemeColor(label, Label.TextColorProperty, "TextPrimaryLight", "TextPrimaryDark");
        return label;
    }

    /// <summary>Send this protocol to a workout - conditioning entries carry the same
    /// ref + snapshot shape as complexes, so one workout can hold both kinds.</summary>
    private async void OnAddToWorkout(object? sender, EventArgs e)
    {
        try
        {
            await WorkoutPicker.AddAsync(this, _bundle, new WorkoutEntry
            {
                RefType = WorkoutEntry.RefConditioning,
                RefId = _protocol.Id,
                NameSnapshot = _protocol.Name,
            });
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
        }
    }
}
