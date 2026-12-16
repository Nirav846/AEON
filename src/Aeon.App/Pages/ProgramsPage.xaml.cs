using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App.Pages;

public partial class ProgramsPage : ContentPage
{
    private readonly BundleService _bundle;

    public ProgramsPage(BundleService bundle)
    {
        InitializeComponent();
        _bundle = bundle;
        ThemeBindings.BindThemeImage(SettingsItem, ToolbarItem.IconImageSourceProperty, "gear_light.png", "gear_dark.png");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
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
        var groups = ProgramBrowseQuery.Groups(_bundle.Data!.Programs);
        ProgramsList.ItemsSource = groups;
        var count = groups.Sum(g => g.Items.Count);
        EmptyLabel.IsVisible = count == 0;
        ProgramsList.IsVisible = count > 0;
        FooterLabel.Text = count == 0 ? string.Empty : $"{count} program{(count == 1 ? "" : "s")}";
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
