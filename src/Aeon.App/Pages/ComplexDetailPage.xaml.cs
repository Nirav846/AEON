using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.App.Controls;
using Microsoft.Maui.Controls;
using Aeon.Data;
using static Aeon.App.Services.ThemeBindings;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class ComplexDetailPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly FlagStore? _flags;
    private readonly Complex _complex;

    public ComplexDetailPage(BundleService bundle, Complex complex)
    {
        InitializeComponent();
        _bundle = bundle;
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _pins = services?.GetService<PinStore>();
        _flags = services?.GetService<FlagStore>();
        _complex = complex;
        Title = complex.Name;
        Build();
        GlossarySection.Show(Body);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        UpdatePinIcon();
    }

    private void UpdatePinIcon()
    {
        var pinned = PinRules.IsComplexPinned(_pins?.Pins, _complex.Id, _bundle.Data?.ComplexRedirects);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        ThemeBindings.BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleComplexAsync(_complex.Id, _complex.Name, _bundle.Data?.ComplexRedirects);
        UpdatePinIcon();
    }

    private async void OnFlag(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await FlagUi.SaveFlagAsync(this, _flags, "complex", _complex.Id, _complex.Name);
    }

    private void Build()
    {
        var name = new Label
        {
            Text = _complex.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        TextSelection.SetIsTextSelectable(name, true);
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
            var shown = _complex.AlsoSuits.Where(s => !SportVisibility.IsSportHidden(AppPrefs.Instance, s)).ToList();
            if (shown.Count > 0) footers.Add("also suits: " + string.Join(", ", shown));
        }
        if (_complex.AlsoSuitsRoles is { Count: > 0 })
        {
            var roles = _complex.AlsoSuitsRoles.Where(r => !SportVisibility.IsRoleHidden(AppPrefs.Instance, _complex.Sport, r)).ToList();
            if (roles.Count > 0) footers.Add("also suits roles: " + string.Join(", ", roles));
        }
        if (_complex.Sources is { Count: > 0 })
        {
            footers.Add("sources: " + string.Join(", ", _complex.Sources));
        }
        if (footers.Count > 0)
        {
            var footerLabel = new Label
            {
                Text = string.Join(Environment.NewLine, footers),
                FontSize = 12,
            };
            BindThemeColor(footerLabel, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            TextSelection.SetIsTextSelectable(footerLabel, true);
            Body.Add(footerLabel);
        }
    }

    private void AddSection(string header, string body)
    {
        var headerLabel = new Label
        {
            Text = header,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 18, 0, 0),
        };
        BindThemeColor(headerLabel, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        Body.Add(headerLabel);

        var bodyLabel = new Label
        {
            Text = body,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(bodyLabel, true);
        Body.Add(bodyLabel);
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