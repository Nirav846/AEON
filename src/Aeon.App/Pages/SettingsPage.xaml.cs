using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Maui.Storage;

namespace Aeon.App.Pages;

public partial class SettingsPage : ContentPage
{
    private bool _syncing;

    public SettingsPage()
    {
        InitializeComponent();
        SetCurrentChoice();
    }

    private void SetCurrentChoice()
    {
        _syncing = true;
        var choice = ThemeChoiceParser.Parse(Preferences.Default.Get(ThemeChoiceParser.PreferenceKey, "system"));
        SystemThemeRadio.IsChecked = choice == ThemeChoice.System;
        LightThemeRadio.IsChecked = choice == ThemeChoice.Light;
        DarkThemeRadio.IsChecked = choice == ThemeChoice.Dark;
        _syncing = false;
    }

    private void OnThemeChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (_syncing || !e.Value)
        {
            return;
        }

        var choice = sender switch
        {
            RadioButton rb when ReferenceEquals(rb, LightThemeRadio) => ThemeChoice.Light,
            RadioButton rb when ReferenceEquals(rb, DarkThemeRadio) => ThemeChoice.Dark,
            _ => ThemeChoice.System,
        };

        if (Application.Current is not null)
        {
            Application.Current.UserAppTheme = choice switch
            {
                ThemeChoice.Light => AppTheme.Light,
                ThemeChoice.Dark => AppTheme.Dark,
                _ => AppTheme.Unspecified,
            };
        }

        Preferences.Default.Set(ThemeChoiceParser.PreferenceKey, ThemeChoiceParser.ToStorageValue(choice));
    }

    private async void OnCheckForUpdates(object? sender, EventArgs e)
    {
        await UpdateService.PromptIfAvailableAsync(this, force: true);
    }
}
