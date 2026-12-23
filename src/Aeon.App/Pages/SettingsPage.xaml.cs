using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Maui.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App.Pages;

public partial class SettingsPage : ContentPage
{
    private bool _syncing;
    private bool _checkingData;
    private readonly BackupService? _backup;
    private readonly FlagStore? _flags;
    private readonly BundleService? _bundle;

    public SettingsPage()
    {
        InitializeComponent();
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _backup = services?.GetService<BackupService>();
        _flags = services?.GetService<FlagStore>();
        _bundle = services?.GetService<BundleService>();
        _backup?.EnsureSubscribed();
        SetCurrentChoice();
        RefreshBackup();
        RefreshDataStatus();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        RefreshBackup();
        RefreshDataStatus();
        if (_flags is not null)
        {
            await _flags.LoadAsync();
            var count = _flags.Flags.Count;
            FlaggedCountLabel.Text = count == 1 ? "1 flagged item saved on this device." : $"{count} flagged items saved on this device.";
        }
    }

    private void SetCurrentChoice()
    {
        _syncing = true;
        var choice = ThemeChoiceParser.Parse(Preferences.Default.Get(ThemeChoiceParser.PreferenceKey, "system"));
        SystemThemeRadio.IsChecked = choice == ThemeChoice.System;
        LightThemeRadio.IsChecked = choice == ThemeChoice.Light;
        DarkThemeRadio.IsChecked = choice == ThemeChoice.Dark;
        TrueBlackThemeRadio.IsChecked = choice == ThemeChoice.TrueBlack;
        _syncing = false;
    }

    private void OnThemeChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (_syncing || !e.Value)
        {
            return;
        }

        var previous = ThemeChoiceParser.Parse(Preferences.Default.Get(ThemeChoiceParser.PreferenceKey, "system"));
        var choice = sender switch
        {
            RadioButton rb when ReferenceEquals(rb, LightThemeRadio) => ThemeChoice.Light,
            RadioButton rb when ReferenceEquals(rb, DarkThemeRadio) => ThemeChoice.Dark,
            RadioButton rb when ReferenceEquals(rb, TrueBlackThemeRadio) => ThemeChoice.TrueBlack,
            _ => ThemeChoice.System,
        };

        Preferences.Default.Set(ThemeChoiceParser.PreferenceKey, ThemeChoiceParser.ToStorageValue(choice));

        if (Application.Current is not null)
        {
            // True black swaps dark semantic resource values before first window.
            // Switching to/from it at runtime cannot fully recolor already-loaded pages,
            // so we apply the theme mode now and ask for restart only for that transition.
            if (choice == ThemeChoice.TrueBlack || previous == ThemeChoice.TrueBlack)
            {
                App.ApplyTrueBlackPalette(choice);
                Application.Current.UserAppTheme = choice switch
                {
                    ThemeChoice.Light => AppTheme.Light,
                    ThemeChoice.Dark or ThemeChoice.TrueBlack => AppTheme.Dark,
                    _ => AppTheme.Unspecified,
                };
                ThemeRestartHint.IsVisible = true;
                return;
            }

            Application.Current.UserAppTheme = choice switch
            {
                ThemeChoice.Light => AppTheme.Light,
                ThemeChoice.Dark => AppTheme.Dark,
                _ => AppTheme.Unspecified,
            };
        }

        ThemeRestartHint.IsVisible = false;
    }

    private async void OnOpenFavourites(object? sender, EventArgs e)
    {
        var services = Application.Current?.Handler?.MauiContext?.Services;
        if (services is null) return;
        await Navigation.PushAsync(new FavouritesPage(
            services.GetRequiredService<BundleService>(),
            services.GetRequiredService<PinStore>(),
            services.GetRequiredService<WorkoutStore>()));
    }

    private async void OnOpenFlaggedItems(object? sender, EventArgs e)
    {
        if (_flags is null) return;
        await Navigation.PushAsync(new FlaggedItemsPage(_flags));
    }

    private async void OnOpenWorkouts(object? sender, EventArgs e)
    {
        await WorkoutsPage.OpenAsync(Navigation);
    }

    private async void OnCheckForUpdates(object? sender, EventArgs e)
    {
        await UpdateService.PromptIfAvailableAsync(this, force: true);
    }

    private async void OnCheckForData(object? sender, EventArgs e)
    {
        if (_checkingData || _bundle is null)
        {
            return;
        }

        _checkingData = true;
        CheckDataButton.IsEnabled = false;
        DataStatusLabel.Text = "Checking for new data...";

        try
        {
            var result = await _bundle.ReloadAsync();
            DataStatusLabel.Text = result.UserMessage;
            RefreshDataStatus();
            if (result.Outcome == BundleReloadOutcome.Updated)
            {
                await DisplayAlertAsync("Data", result.UserMessage, "OK");
                RebuildShell();
            }
        }
        catch
        {
            DataStatusLabel.Text = "Could not check. Try again in a few minutes.";
        }
        finally
        {
            _checkingData = false;
            CheckDataButton.IsEnabled = true;
        }
    }

    private void RefreshDataStatus()
    {
        if (_bundle is null)
        {
            DataVersionLabel.Text = "Data version unavailable.";
            return;
        }

        if (!_bundle.IsLoaded)
        {
            DataVersionLabel.Text = "Data not loaded yet.";
            return;
        }

        var built = _bundle.Data?.GeneratedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "unknown";
        DataVersionLabel.Text = $"Current version: {_bundle.Version} (built {built})";
    }

    private static void RebuildShell()
    {
        if (Application.Current?.Windows.Count > 0)
        {
            Application.Current.Windows[0].Page = new AppShell();
        }
    }

    private void RefreshBackup()
    {
        if (_backup is null)
        {
            BackupStatusLabel.Text = "Backup is not available on this device.";
            BackupLocationLabel.Text = "";
            BackupLastLabel.Text = "";
            AutoBackupButton.Text = "Choose backup file";
            TurnOffBackupButton.IsEnabled = false;
            return;
        }

        var hasTarget = _backup.HasTarget;
        var lastError = _backup.LastError;
        BackupStatusLabel.Text = hasTarget
            ? (string.IsNullOrWhiteSpace(lastError) ? "Auto backup is on." : lastError)
            : "Auto backup is off.";
        BackupLocationLabel.Text = hasTarget ? $"File: {_backup.TargetName ?? "selected"}" : "No backup file selected.";
        BackupLastLabel.Text = _backup.LastBackupUtc is DateTimeOffset dt
            ? $"Last backup: {dt.ToLocalTime():yyyy-MM-dd HH:mm}"
            : "Last backup: never";
        AutoBackupButton.Text = hasTarget ? "Choose different file" : "Choose backup file";
        TurnOffBackupButton.IsEnabled = hasTarget;
    }

    private async void OnChooseBackupFile(object? sender, EventArgs e)
    {
        if (_backup is null) return;
        try
        {
            var result = await _backup.PickAutoBackupTargetAsync();
            if (result.Ok)
            {
                var backup = await _backup.BackupNowAsync();
                await DisplayAlertAsync("Auto backup", backup.Ok ? "Auto backup is on. " + backup.Message : backup.Message, "OK");
            }
            else if (!string.Equals(result.Error, "No file selected.", StringComparison.Ordinal))
            {
                await DisplayAlertAsync("Auto backup", result.Error ?? "Could not select file.", "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Auto backup", ex.Message, "OK");
        }
        finally
        {
            RefreshBackup();
        }
    }

    private async void OnBackupNow(object? sender, EventArgs e)
    {
        if (_backup is null) return;
        var result = await _backup.BackupNowAsync();
        RefreshBackup();
        await DisplayAlertAsync("Backup", result.Message, "OK");
    }

    private async void OnRestoreFromFile(object? sender, EventArgs e)
    {
        if (_backup is null) return;
        await _backup.RestoreFromPickerAsync(this, isLaunchPrompt: false);
        RefreshBackup();
    }

    private void OnTurnOffBackup(object? sender, EventArgs e)
    {
        _backup?.TurnOffAutoBackup();
        RefreshBackup();
    }
}
