using Aeon.App.Services;
using Aeon.App.Controls;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;

namespace Aeon.App.Pages;

/// <summary>
/// One Care card. "Back off or refer" starts collapsed; everything below is a
/// fast lookup. A no-equipment toggle filters stability/strength to no_equip
/// rows, while mobility rows always show.
/// </summary>
public partial class CareCardDetailPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly FlagStore? _flags;
    private readonly CareCard _card;
    private readonly VerticalStackLayout _backOffDetails = new() { Spacing = 4, IsVisible = false };
    private Button? _backOffToggle;
    private bool _backOffExpanded;
    private bool _noEquipOnly;

    private static string BackOffText(bool expanded)
        => expanded ? "Back off or refer  ▾" : "Back off or refer  ▸";

    private static string CareItemTitle(int number, string name, string dose)
        => string.Equals(dose.Trim(), "as written", StringComparison.OrdinalIgnoreCase)
            ? $"{number}. {name}"
            : $"{number}. {name} — {dose}";

    private void OnToggleBackOff(object? sender, EventArgs e)
    {
        _backOffExpanded = !_backOffExpanded;
        _backOffDetails.IsVisible = _backOffExpanded;
        if (_backOffToggle is not null)
        {
            _backOffToggle.Text = BackOffText(_backOffExpanded);
        }
    }

    public CareCardDetailPage(BundleService bundle, CareCard card)
    {
        InitializeComponent();
        _bundle = bundle;
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _pins = services?.GetService<PinStore>();
        _flags = services?.GetService<FlagStore>();
        _card = card;
        Title = card.Title;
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
        var pinned = PinRules.IsCareCardPinned(_pins?.Pins, _card.CardId);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        ThemeBindings.BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleCareCardAsync(_card.CardId, _card.Title);
        UpdatePinIcon();
    }

    private async void OnFlag(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await FlagUi.SaveFlagAsync(this, _flags, "care_card", _card.CardId, _card.Title);
    }

    private void Build()
    {
        Body.Clear();
        var titleLabel = new Label
        {
            Text = _card.Title,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };
        TextSelection.SetIsTextSelectable(titleLabel, true);
        Body.Add(titleLabel);

        var summaryLabel = new Label
        {
            Text = _card.Summary,
            Style = (Style)Application.Current!.Resources["CardSubtitle"],
            LineBreakMode = LineBreakMode.WordWrap,
        };
        TextSelection.SetIsTextSelectable(summaryLabel, true);
        Body.Add(summaryLabel);

        // Collapsed by default. A Button + Stack is used instead of Expander so
        // the page compiles against the MAUI controls actually referenced here.
        _backOffToggle = new Button
        {
            Text = BackOffText(false),
            HorizontalOptions = LayoutOptions.Start,
        };
        _backOffToggle.Clicked += OnToggleBackOff;
        Body.Add(_backOffToggle);
        _backOffDetails.Clear();
        foreach (var line in _card.BackOff?.ReferIf ?? new List<string>())
        {
            var label = new Label { Text = "• " + line, LineBreakMode = LineBreakMode.WordWrap };
            TextSelection.SetIsTextSelectable(label, true);
            _backOffDetails.Add(label);
        }
        if (!string.IsNullOrWhiteSpace(_card.BackOff?.Note))
        {
            var label = new Label
            {
                Text = _card.BackOff!.Note,
                Style = (Style)Application.Current.Resources["CardSubtitle"],
                LineBreakMode = LineBreakMode.WordWrap,
            };
            TextSelection.SetIsTextSelectable(label, true);
            _backOffDetails.Add(label);
        }
        _backOffDetails.IsVisible = _backOffExpanded;
        Body.Add(_backOffDetails);

        if (_card.PainGuide is { } pain)
        {
            AddList("Pain guide (out of 10)", new[] { $"Green: {pain.Green}", $"Amber: {pain.Amber}", $"Red: {pain.Red}" });
        }
        AddList("Swaps", (_card.Swaps ?? new List<CareSwap>()).Select(s => $"{s.When}: {s.SwapTo}"));
        AddList("Checks", _card.Checks ?? new List<string>());
        if (_card.CheckNearby is { Count: > 0 } nearby)
        {
            AddList("Check above and below", nearby.Select(n => $"{n.Area}: {n.Test}"));
        }
        if (_card.WarmUp is { Count: > 0 } warmUp)
        {
            AddList("Today's warm-up", warmUp);
        }
        if (_card.StageTests is { } stage)
        {
            AddList("Ready for the next stage", new[] { $"Move to build: {stage.Build}", $"Move to full: {stage.Full}" });
        }

        var toggle = new Switch { IsToggled = _noEquipOnly };
        toggle.Toggled += (_, e) =>
        {
            _noEquipOnly = e.Value;
            RebuildLists(_noEquipOnly);
        };
        Body.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)
            },
            Children =
            {
                new Label { Text = "No equipment", VerticalTextAlignment = TextAlignment.Center },
                toggle,
            }
        });

        AddSection("MOBILITY", CareResolver.FilterItems(_card.Mobility, _noEquipOnly, isMobility: true));
        AddSection("STABILITY", CareResolver.FilterItems(_card.Stability, _noEquipOnly));
        AddSection("STRENGTH", CareResolver.FilterItems(_card.Strength, _noEquipOnly));
    }

    private void RebuildLists(bool noEquipOnly)
    {
        // Only the three item sections are rebuilt; the card header, collapsed
        // back-off panel, checks, swaps and the toggle stay in place.
        for (var i = Body.Count - 1; i >= 0; i--)
        {
            if (Body[i] is Label { ClassId: "care_section_heading" })
            {
                Body.RemoveAt(i);
                continue;
            }
            if (Body[i] is Border { } border && border.ClassId?.StartsWith("care_section_", StringComparison.Ordinal) == true)
            {
                Body.RemoveAt(i);
            }
        }
        AddSection("MOBILITY", CareResolver.FilterItems(_card.Mobility, noEquipOnly, isMobility: true));
        AddSection("STABILITY", CareResolver.FilterItems(_card.Stability, noEquipOnly));
        AddSection("STRENGTH", CareResolver.FilterItems(_card.Strength, noEquipOnly));
    }

    private void AddList(string title, IEnumerable<string> lines)
    {
        var items = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (items.Count == 0) return;
        AddHeading(title.ToUpperInvariant());
        foreach (var line in items)
        {
            var label = new Label { Text = "• " + line, LineBreakMode = LineBreakMode.WordWrap };
            TextSelection.SetIsTextSelectable(label, true);
            Body.Add(label);
        }
    }

    private void AddHeading(string text)
    {
        var label = new Label
        {
            Text = text,
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 10, 0, 0),
        };
        ThemeBindings.BindThemeColor(label, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        label.ClassId = "care_section_heading";
        Body.Add(label);
    }

    private void AddSection(string title, IReadOnlyList<CareItem> items)
    {
        if (items.Count == 0) return;
        AddHeading(title);
        var stack = new VerticalStackLayout { Spacing = 6 };
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var row = new VerticalStackLayout { Spacing = 2 };
            var name = new Label
            {
                Text = CareItemTitle(i + 1, item.Name, item.Dose),
                Style = (Style)Application.Current!.Resources["CardTitle"],
            };
            if (item.ComplexId.HasValue)
            {
                var lookup = CareResolver.LookupComplex(_bundle.Data, item.ComplexId.Value);
                name.Text = CareItemTitle(i + 1, lookup.Name, item.Dose);
                if (lookup.Found)
                {
                    var captured = item.ComplexId.Value;
                    name.GestureRecognizers.Add(new TapGestureRecognizer
                    {
                        Command = new Command(async () => await OpenComplexAsync(captured))
                    });
                }
            }
            TextSelection.SetIsTextSelectable(name, true);
            row.Add(name);
            if (!string.IsNullOrWhiteSpace(item.Cue))
            {
                var cueLabel = new Label
                {
                    Text = item.Cue,
                    Style = (Style)Application.Current.Resources["CardSubtitle"],
                    LineBreakMode = LineBreakMode.WordWrap,
                };
                TextSelection.SetIsTextSelectable(cueLabel, true);
                row.Add(cueLabel);
            }
            var tags = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Tag)) tags.Add(item.Tag!.Trim());
            if (!string.IsNullOrWhiteSpace(item.Equipment)) tags.Add(item.Equipment!.Trim());
            if (tags.Count > 0)
            {
                var tagLabel = new Label
                {
                    Text = string.Join(" · ", tags),
                    Style = (Style)Application.Current.Resources["CardSubtitle"],
                };
                ThemeBindings.BindThemeColor(tagLabel, Label.TextColorProperty, "AccentTextLight", "AccentDark");
                TextSelection.SetIsTextSelectable(tagLabel, true);
                row.Add(tagLabel);
            }
            stack.Add(row);
        }
        var border = new Border
        {
            Style = (Style)Application.Current.Resources["CardBorder"],
            Content = stack,
            ClassId = "care_section_" + title.ToLowerInvariant(),
        };
        Body.Add(border);
    }

    private async Task OpenComplexAsync(int id)
    {
        var lookup = CareResolver.LookupComplex(_bundle.Data, id);
        if (!lookup.Found)
        {
            await DisplayAlertAsync("No longer available", "This linked complex is no longer in the bundle.", "OK");
            return;
        }
        var complexes = _bundle.Data!.Complexes ?? new List<Complex>();
        var complex = ComplexResolver.Resolve(complexes, _bundle.Data.ComplexRedirects, id).Complex;
        if (complex is not null)
        {
            await Navigation.PushAsync(new ComplexDetailPage(_bundle, complex));
        }
    }

    private async void OnCopyCard(object? sender, EventArgs e)
    {
        var text = ClipboardTextFormatter.ForCareCard(_card, _bundle.Data);
        await Clipboard.Default.SetTextAsync(text);
        await DisplayAlertAsync("Copied", "Card copied to clipboard.", "OK");
    }
}
