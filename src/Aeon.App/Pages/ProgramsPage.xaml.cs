using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class ProgramsPage : ContentPage
{
    private readonly BundleService _bundle;
    private readonly PinStore? _pins;
    private bool _showDayWorkouts = true;

    public ProgramsPage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
        _pins = Application.Current?.Handler?.MauiContext?.Services.GetService<PinStore>();
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
    }



    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_pins is not null) await _pins.LoadAsync();
        if (_bundle.Data is not null)
        {
            Populate();
            return;
        }

        Loading.IsVisible = Loading.IsRunning = true;
        await _bundle.LoadAsync();
        Loading.IsVisible = Loading.IsRunning = false;

        if (_bundle.Data is null)
        {
            FooterLabel.Text = $"No data: {_bundle.Error}";
            return;
        }

        Populate();
    }

    private void Populate()
    {
        var dayGroups = DayWorkoutBrowseQuery.Groups(_bundle.Data!.DayWorkouts, _pins?.Pins);
        DayWorkoutsList.ItemsSource = dayGroups;
        var dayCount = dayGroups.Sum(g => g.Items.Count);

        var groups = ProgramBrowseQuery.Groups(_bundle.Data!.Programs, _pins?.Pins);
        ProgramsList.ItemsSource = groups;
        var count = groups.Sum(g => g.Items.Count);

        ApplySection();
        FooterLabel.Text = $"{dayCount} day workout{(dayCount == 1 ? "" : "s")} / {count} weekly program{(count == 1 ? "" : "s")}";
    }

    private void ApplySection()
    {
        DayWorkoutsList.IsVisible = _showDayWorkouts;
        ProgramsList.IsVisible = !_showDayWorkouts;
        var dayCount = (_bundle.Data?.DayWorkouts?.Count) ?? 0;
        var progCount = (_bundle.Data?.Programs?.Count) ?? 0;
        EmptyLabel.IsVisible = _showDayWorkouts ? dayCount == 0 : progCount == 0;
        EmptyLabel.Text = _showDayWorkouts ? "No day workouts yet" : "No programs yet";
    }

    private void OnShowDayWorkouts(object? sender, EventArgs e)
    {
        _showDayWorkouts = true;
        ApplySection();
    }

    private void OnShowWeeklyPrograms(object? sender, EventArgs e)
    {
        _showDayWorkouts = false;
        ApplySection();
    }

    private async void OnDayWorkoutSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not DayWorkoutRow row)
        {
            return;
        }
        DayWorkoutsList.SelectedItem = null;
        await Navigation.PushAsync(new DayWorkoutDetailPage(row.Workout));
    }

    private async void OnProgramSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ProgramRow row)
        {
            return;
        }

        ProgramsList.SelectedItem = null;
        await Navigation.PushAsync(new ProgramDetailPage(_bundle, row.Program));
    }

    private async void OnSettingsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new SettingsPage());
    }
}
