using Aeon.App.Models;
using Aeon.App.Services;
using Aeon.App.Controls;
using Aeon.Data;
using Microsoft.Maui.Controls;
using static Aeon.App.Services.ThemeBindings;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class ProtocolDetailPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly FlagStore? _flags;
    private readonly ConditioningProtocol _protocol;

    public ProtocolDetailPage(BundleService bundle, ConditioningProtocol protocol)
    {
        InitializeComponent();
        _bundle = bundle;
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _pins = services?.GetService<PinStore>();
        _flags = services?.GetService<FlagStore>();
        _protocol = protocol;
        Title = protocol.Name;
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
        var pinned = PinRules.IsConditioningPinned(_pins?.Pins, _protocol.Id);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        ThemeBindings.BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleConditioningAsync(_protocol.Id, _protocol.Name);
        UpdatePinIcon();
    }

    private async void OnFlag(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await FlagUi.SaveFlagAsync(this, _flags, "conditioning", _protocol.Id, _protocol.Name);
    }

    private void Build()
    {
        var nameLabel = new Label
        {
            Text = _protocol.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        TextSelection.SetIsTextSelectable(nameLabel, true);
        Body.Add(nameLabel);

        var chips = new Label
        {
            Text = $"{_protocol.Sport} · {_protocol.Modality}",
            FontSize = 13,
        };
        BindThemeColor(chips, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        Body.Add(chips);

        AddSection("Work : rest", _protocol.WorkToRest);
        if (!string.IsNullOrWhiteSpace(_protocol.HowTo))
            AddSection("How to perform", _protocol.HowTo);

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
        var bodyLabel = new Label
        {
            Text = body,
            FontSize = 15,
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(bodyLabel, true);
        Body.Add(bodyLabel);
    }

    private static Label Header(string text)
    {
        var label = new Label
        {
            Text = text,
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
        TextSelection.SetIsTextSelectable(label, true);
        BindThemeColor(label, Label.TextColorProperty, raw is null ? "TextSecondaryLight" : "TextPrimaryLight", raw is null ? "TextSecondaryDark" : "TextPrimaryDark");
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