using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class FavouritesPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore _pins;
    private readonly WorkoutStore _workouts;
    private IReadOnlyList<FavouriteGroup> _groups = Array.Empty<FavouriteGroup>();

    public FavouritesPage(BundleService bundle, PinStore pins, WorkoutStore workouts)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = pins;
        _workouts = workouts;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle.Data is null) await _bundle.LoadAsync();
        await _pins.LoadAsync();
        await _workouts.LoadAsync();
        Refresh();
    }

    private void Refresh()
    {
        var workoutRefs = _workouts.Workouts.Select(w => new FavouriteWorkoutRef(w.Id, w.Name)).ToList();
        _groups = FavouritesResolver.Resolve(_bundle.Data, _pins.Pins, workoutRefs);
        FavouritesList.ItemsSource = _groups;
        EmptyLabel.IsVisible = _groups.Count == 0;
        FavouritesList.IsVisible = _groups.Count > 0;
    }

    private async void OnSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FavouriteItem item) return;
        FavouritesList.SelectedItem = null;
        if (!item.Available)
        {
            await DisplayAlertAsync("No longer available", "This item is no longer in the current data.", "OK");
            return;
        }
        await OpenAsync(item);
    }

    private async Task OpenAsync(FavouriteItem item)
    {
        switch (item.Kind)
        {
            case PinType.Complex:
                if (item.ComplexId is null) return;
                var (complex, _) = ComplexResolver.Resolve(_bundle.Data?.Complexes ?? new List<Complex>(), _bundle.Data?.ComplexRedirects, item.ComplexId.Value);
                if (complex is null) { await Missing(); return; }
                await Navigation.PushAsync(new ComplexDetailPage(_bundle, complex));
                return;
            case PinType.Conditioning:
                var protocol = (_bundle.Data?.Conditioning ?? new List<ConditioningProtocol>()).FirstOrDefault(p => p.Id == item.ConditioningId);
                if (protocol is null) { await Missing(); return; }
                await Navigation.PushAsync(new ProtocolDetailPage(_bundle, protocol));
                return;
            case PinType.Program:
                var program = (_bundle.Data?.Programs ?? new List<Program>()).FirstOrDefault(p => p.Id == item.ProgramId);
                if (program is null) { await Missing(); return; }
                await Navigation.PushAsync(new ProgramDetailPage(_bundle, program));
                return;
            case PinType.DayWorkout:
                var dw = (_bundle.Data?.DayWorkouts ?? new List<DayWorkout>()).FirstOrDefault(w => w.Id == item.DayWorkoutId);
                if (dw is null) { await Missing(); return; }
                await Navigation.PushAsync(new DayWorkoutDetailPage(dw));
                return;
            case PinType.Workout:
                var workout = _workouts.Workouts.FirstOrDefault(w => string.Equals(w.Id, item.WorkoutId, StringComparison.Ordinal));
                if (workout is null) { await Missing(); return; }
                await Navigation.PushAsync(new WorkoutDetailPage(_workouts, _bundle, workout));
                return;
            case PinType.CareCard:
                var card = (_bundle.Data?.Care?.Cards ?? new List<CareCard>()).FirstOrDefault(c => string.Equals(c.CardId, item.CareCardId, StringComparison.Ordinal));
                if (card is null) { await Missing(); return; }
                await Navigation.PushAsync(new CareCardDetailPage(_bundle, card));
                return;
        }
        Task Missing() => DisplayAlertAsync("No longer available", "This item is no longer in the current data.", "OK");
    }

    private async void OnUnpinClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not FavouriteItem item) return;
        if (!item.Available)
        {
            await RemoveUnavailablePin(item);
            Refresh();
            return;
        }

        switch (item.Kind)
        {
            case PinType.Complex:
                if (item.ComplexId.HasValue) await _pins.ToggleComplexAsync(item.ComplexId.Value, item.Name, _bundle.Data?.ComplexRedirects);
                break;
            case PinType.Conditioning:
                if (item.ConditioningId.HasValue) await _pins.ToggleConditioningAsync(item.ConditioningId.Value, item.Name);
                break;
            case PinType.Program:
                var program = (_bundle.Data?.Programs ?? new List<Program>()).FirstOrDefault(p => p.Id == item.ProgramId);
                if (program is not null) await _pins.ToggleProgramAsync(program, _bundle.Data?.Programs);
                else await RemoveUnavailablePin(item);
                break;
            case PinType.DayWorkout:
                if (item.DayWorkoutId.HasValue) await _pins.ToggleDayWorkoutAsync(item.DayWorkoutId.Value, item.Name);
                break;
            case PinType.Workout:
                if (!string.IsNullOrWhiteSpace(item.WorkoutId)) await _pins.ToggleWorkoutAsync(item.WorkoutId!, item.Name);
                break;
            case PinType.CareCard:
                if (!string.IsNullOrWhiteSpace(item.CareCardId)) await _pins.ToggleCareCardAsync(item.CareCardId!, item.Name);
                break;
        }
        Refresh();
    }

    private async Task RemoveUnavailablePin(FavouriteItem item)
    {
        var remaining = _pins.Pins.Where(p => !(string.Equals(p.Type, item.Kind, StringComparison.Ordinal)
            && string.Equals(PinRules.IdKey(p.Id), item.Kind switch
            {
                PinType.Complex => item.ComplexId?.ToString(),
                PinType.Conditioning => item.ConditioningId?.ToString(),
                PinType.Program => item.ProgramId?.ToString(),
                PinType.DayWorkout => item.DayWorkoutId?.ToString(),
                PinType.Workout => item.WorkoutId,
                PinType.CareCard => item.CareCardId,
                _ => null
            }, StringComparison.Ordinal))).ToList();
        await _pins.ReplaceAllAsync(remaining);
    }
}
