using Aeon.App.Models;
using Aeon.App.Services;

using Aeon.Data;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using static Aeon.App.Services.ThemeBindings;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

/// <summary>One workout: header, ordered exercise cards (tap a card to edit its
/// freeform prescription or remove it), and export/delete actions. Every render
/// resolves entries live against the current bundle, so what's on screen is always
/// the current text of the source record - never a stale copy.</summary>
public partial class WorkoutDetailPage : ContentPage
{
    private readonly WorkoutStore _store;
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private readonly Workout _workout;

    public WorkoutDetailPage(WorkoutStore store, BundleService bundle, Workout workout)
    {
        InitializeComponent();
        _store = store;
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        _workout = workout;
        Title = workout.Name;
        Build();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        UpdatePinIcon();
    }

    private void UpdatePinIcon()
    {
        var pinned = PinRules.IsWorkoutPinned(_pins?.Pins, _workout.Id);
        PinItem.Text = pinned ? "Unpin" : "Pin";
        ThemeBindings.BindPinImage(PinItem, pinned);
    }

    private async void OnTogglePin(object? sender, EventArgs e)
    {
        if (_pins is null) return;
        await _pins.ToggleWorkoutAsync(_workout.Id, _workout.Name);
        UpdatePinIcon();
    }

    private void Build()
    {
        Body.Clear();

        Body.Add(new Label
        {
            Text = _workout.Name,
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        });

        if (!string.IsNullOrWhiteSpace(_workout.Meta))
        {
            var meta = new Label
            {
                Text = _workout.Meta,
                FontSize = 13,
            };
            BindThemeColor(meta, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            Body.Add(meta);
        }

        var exercisesHeader = new Label
        {
            Text = "EXERCISES",
            FontSize = 12,
            FontAttributes = FontAttributes.Bold,
            CharacterSpacing = 1.1,
            Margin = new Thickness(0, 14, 0, 2),
        };
        BindThemeColor(exercisesHeader, Label.TextColorProperty, "AccentTextLight", "AccentDark");
        Body.Add(exercisesHeader);

        if (_workout.Entries.Count == 0)
        {
            var empty = new Label
            {
                Text = "Nothing yet. Open a complex or conditioning protocol from Complexes, "
                     + "Conditioning or the search icon, then tap Add to workout.",
                FontSize = 14,
                LineBreakMode = LineBreakMode.WordWrap,
            };
            BindThemeColor(empty, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            Body.Add(empty);
            return;
        }

        for (var i = 0; i < _workout.Entries.Count; i++)
        {
            var index = i;
            var entry = _workout.Entries[i];
            var view = WorkoutText.Resolve(_bundle.Data, entry);

            var stack = new VerticalStackLayout { Spacing = 3 };
            stack.Add(new Label
            {
                Text = $"{index + 1}. {view.Name}",
                FontSize = 15,
                FontAttributes = FontAttributes.Bold,
            });

            if (view.Meta is not null)
            {
                var metaLabel = new Label
                {
                    Text = view.Meta,
                    FontSize = 11,
                };
                BindThemeColor(metaLabel, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
                stack.Add(metaLabel);
            }

            // Prescription is the one field Nirav owns - never pulled from the bundle.
            var rx = string.IsNullOrWhiteSpace(entry.Prescription) ? null : entry.Prescription;
            var rxLabel = new Label
            {
                Text = rx is null ? "Rx: tap to add prescription" : $"Rx: {rx}",
                FontSize = 13,
                LineBreakMode = LineBreakMode.WordWrap,
            };
            if (rx is null)
                BindThemeColor(rxLabel, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
            else
                BindThemeColor(rxLabel, Label.TextColorProperty, "TextPrimaryLight", "TextPrimaryDark");
            stack.Add(rxLabel);

            var card = new Border
            {
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(14, 12),
                Margin = new Thickness(0, 4),
                Content = stack,
            };
            BindThemeBrush(card, Border.StrokeProperty, "BorderLight", "BorderDark");

            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await OnEntryTappedAsync(index);
            card.GestureRecognizers.Add(tap);
            Body.Add(card);
        }
    }

    private async Task OnEntryTappedAsync(int index)
    {
        var entry = _workout.Entries[index];
        var view = WorkoutText.Resolve(_bundle.Data, entry);
        var choice = await DisplayActionSheetAsync(
            $"{index + 1}. {view.Name}", "Cancel", null, "Edit prescription", "Remove from workout");

        if (choice == "Edit prescription")
        {
            var text = await DisplayPromptAsync(
                "Prescription",
                "Type it as you'd say it on the floor",
                "Save",
                "Cancel",
                "e.g. 4x5 @ 80% · 90s rest",
                initialValue: entry.Prescription);
            if (text is null)
            {
                return;
            }
            try
            {
                await _store.SetPrescriptionAsync(_workout, index, text);
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Not saved", ex.Message, "OK");
            }
            Build();
        }
        else if (choice == "Remove from workout")
        {
            try
            {
                await _store.RemoveEntryAsync(_workout, index);
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Not saved", ex.Message, "OK");
            }
            Build();
        }
    }

    private async void OnEditDetails(object? sender, EventArgs e)
    {
        // Cancel on either prompt aborts the whole edit - stated in the meta hint so
        // "back out of the second box" is never mistaken for "save what I typed so far".
        var name = await DisplayPromptAsync(
            "Workout name", "Shown at the top of the sheet", "Next", "Cancel",
            initialValue: _workout.Name);
        if (name is null)
        {
            return;
        }
        var meta = await DisplayPromptAsync(
            "Meta line",
            "Context under the name, e.g. 2026-10-15 · Wk 3. Blank removes it; Cancel aborts the edit.",
            "Save",
            "Cancel",
            initialValue: _workout.Meta);
        if (meta is null)
        {
            return;
        }
        try
        {
            await _store.RenameAsync(_workout, name, meta);
            Title = _workout.Name;
            Build();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
        }
    }

    private async void OnExport(object? sender, EventArgs e)
    {
        if (_workout.Entries.Count == 0)
        {
            await DisplayAlertAsync("Nothing to export", "Add at least one exercise first.", "OK");
            return;
        }
        try
        {
            ExportButton.IsEnabled = false;
            var path = await WorkoutPdf.ExportAsync(_workout, _bundle.Data);
            await WorkoutPdf.ShareAsync(path);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Export failed", ex.Message, "OK");
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }

    private async void OnDelete(object? sender, EventArgs e)
    {
        var confirmed = await DisplayAlertAsync(
            "Delete workout", $"Delete \"{_workout.Name}\"? This cannot be undone.", "Delete", "Cancel");
        if (!confirmed)
        {
            return;
        }
        try
        {
            await _store.DeleteAsync(_workout);
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Not saved", ex.Message, "OK");
        }
    }
}