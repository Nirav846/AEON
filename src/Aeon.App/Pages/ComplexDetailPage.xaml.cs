using Aeon.App.Models;
using Aeon.App.Services;
using Microsoft.Maui.Controls;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class ComplexDetailPage : ContentPage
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
    private readonly Complex _complex;

    public ComplexDetailPage(BundleService bundle, Complex complex)
    {
        InitializeComponent();
        _bundle = bundle;
        _complex = complex;
        Title = complex.Name;
        Build();
    }

    private void Build()
    {
        var name = new Label
        {
            Text = _complex.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        Body.Add(name);

        var chips = new Label
        {
            Text = $"{_complex.Sport} · {_complex.Role} · {_complex.Category}",
            FontSize = 13,
        };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

        AddSection("Focus", _complex.Focus);
        AddSection("Execution", _complex.Execution);
        AddSection("Swap", _complex.Swap);

        if (_complex.Equipment is { Count: > 0 })
        {
            AddSection("Equipment", string.Join(" · ", _complex.Equipment));
        }
        if (_complex.SwapEquipment is { Count: > 0 })
        {
            AddSection("Swap equipment", string.Join(" · ", _complex.SwapEquipment));
        }

        if (_complex.Goals is { Count: > 0 })
        {
            AddSection("Goals", string.Join(Environment.NewLine, _complex.Goals.Select(g => "• " + g)));
        }
        if (!string.IsNullOrWhiteSpace(_complex.Muscles))
        {
            AddSection("Muscles", _complex.Muscles!);
        }
        if (!string.IsNullOrWhiteSpace(_complex.HowToPerform))
        {
            AddSection("How to perform", _complex.HowToPerform!);
        }
        if (!string.IsNullOrWhiteSpace(_complex.Guidance))
        {
            AddSection("Guidance", _complex.Guidance!);
        }
        if (!string.IsNullOrWhiteSpace(_complex.Manual?.Cue))
        {
            AddSection("Coach cue", _complex.Manual!.Cue);
        }
        if (!string.IsNullOrWhiteSpace(_complex.Manual?.Why))
        {
            AddSection("Why it exists", _complex.Manual!.Why);
        }

        var footers = new List<string>();
        if (!string.IsNullOrWhiteSpace(_complex.PatternId))
        {
            footers.Add(_complex.PatternId);
        }
        if (_complex.AlsoSuits is { Count: > 0 })
        {
            footers.Add("also suits: " + string.Join(", ", _complex.AlsoSuits));
        }
        if (_complex.AlsoSuitsRoles is { Count: > 0 })
        {
            footers.Add("also suits roles: " + string.Join(", ", _complex.AlsoSuitsRoles));
        }
        if (_complex.Sources is { Count: > 0 })
        {
            footers.Add("sources: " + string.Join(", ", _complex.Sources));
        }
        if (footers.Count > 0)
        {
            var footer = new Label
            {
                Text = string.Join(Environment.NewLine, footers),
                FontSize = 12,
            };
            BindThemeColor(footer, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            Body.Add(footer);
        }
    }

    private void AddSection(string header, string body)
    {
        var label = new Label
        {
            Text = header,
            // Section headers sit above the record title's subtitle and below the
            // title itself: uppercase, letter-spaced, accent-coloured, so a long
            // why/cue block reads as its own section rather than running on from
            // the field above it.
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 18, 0, 0),
        };
        BindThemeColor(label, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        Body.Add(label);
        Body.Add(new Label
        {
            Text = body,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        });
    }

    /// <summary>Send this complex to a workout. The entry stores only ref_type +
    /// id (resolved live against the bundle from now on) plus this name as a
    /// snapshot, so it still renders if the record ever leaves the bundle.</summary>
    private async void OnAddToWorkout(object? sender, EventArgs e)
    {
        try
        {
            await WorkoutPicker.AddAsync(this, _bundle, new WorkoutEntry
            {
                RefType = WorkoutEntry.RefComplex,
                RefId = _complex.Id,
                NameSnapshot = _complex.Name,
            });
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
        }
    }
}