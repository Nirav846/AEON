using Aeon.App.Models;
using Aeon.Data;
using Microsoft.Maui.Storage;
using Microsoft.Maui.Controls;

namespace Aeon.App.Services;

public sealed class BackupService
{
    private const string PrefKeyUri = "backup.target_uri";
    private const string PrefKeyName = "backup.target_name";
    private const string PrefKeyLastBackupUtc = "backup.last_utc";
    private const string PrefKeyLastError = "backup.last_error";
    private const string PrefKeyRestorePromptAnswered = "backup.restore_prompt_answered";
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(2);

    private readonly WorkoutStore _workouts;
    private readonly PinStore _pins;
    private readonly IBackupFileService? _files;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _debounceCts;
    private bool _subscribed;
    private bool _restorePromptChecked;
    private int _suppress;

    public BackupService(WorkoutStore workouts, PinStore pins, IBackupFileService? files = null)
    {
        _workouts = workouts;
        _pins = pins;
        _files = files;
    }

    public string? TargetUri => Normalize(Preferences.Default.Get(PrefKeyUri, ""));
    public string? TargetName => Normalize(Preferences.Default.Get(PrefKeyName, ""));
    public DateTimeOffset? LastBackupUtc
    {
        get
        {
            var raw = Preferences.Default.Get(PrefKeyLastBackupUtc, "");
            return DateTimeOffset.TryParse(raw, out var dto) ? dto : null;
        }
    }
    public string? LastError => Normalize(Preferences.Default.Get(PrefKeyLastError, ""));
    public bool HasTarget => !string.IsNullOrWhiteSpace(TargetUri);

    public void EnsureSubscribed()
    {
        if (_subscribed) return;
        _subscribed = true;
        _workouts.Changed += (_, _) => OnDataChanged();
        _pins.Changed += (_, _) => OnDataChanged();
    }

    public async Task<BackupFilePickResult> PickAutoBackupTargetAsync()
    {
        if (_files is null) return new BackupFilePickResult(false, null, null, "Backup is not available on this device.");
        var result = await _files.PickCreateDestinationAsync("aeon-backup.json");
        if (!result.Ok || string.IsNullOrWhiteSpace(result.Uri))
        {
            return result;
        }

        var old = TargetUri;
        if (!string.IsNullOrWhiteSpace(old) && !string.Equals(old, result.Uri, StringComparison.Ordinal))
        {
            _files.ReleasePersistedPermission(old);
        }

        Preferences.Default.Set(PrefKeyUri, result.Uri);
        Preferences.Default.Set(PrefKeyName, result.DisplayName ?? "aeon-backup.json");
        Preferences.Default.Set(PrefKeyLastError, "");
        return result;
    }

    public void TurnOffAutoBackup()
    {
        var uri = TargetUri;
        if (_files is not null) _files.ReleasePersistedPermission(uri);
        Preferences.Default.Remove(PrefKeyUri);
        Preferences.Default.Remove(PrefKeyName);
        Preferences.Default.Remove(PrefKeyLastError);
    }

    public async Task<(bool Ok, string Message)> BackupNowAsync()
    {
        EnsureSubscribed();
        var uri = TargetUri;
        if (string.IsNullOrWhiteSpace(uri))
            return (false, "No auto backup file selected.");
        if (_files is null)
            return (false, "Backup is not available on this device.");

        try
        {
            await _workouts.LoadAsync();
            await _pins.LoadAsync();
        }
        catch
        {
            // continue with what we have
        }

        var workouts = await _workouts.SnapshotAsync();
        var pins = await _pins.SnapshotAsync();
        var workoutDtos = workouts.Select(ToBackupWorkout).ToList();
        var pinDtos = pins.ToList();

        if (BackupCodec.IsEmpty(workoutDtos, pinDtos))
        {
            const string msg = "Nothing to back up yet. Existing backup was not overwritten.";
            Preferences.Default.Set(PrefKeyLastError, msg);
            return (false, msg);
        }

        if (!_files.CanWriteToUri(uri))
        {
            const string msg = "Backup location permission was lost. Choose the file again.";
            Preferences.Default.Set(PrefKeyLastError, msg);
            return (false, msg);
        }

        await _gate.WaitAsync();
        try
        {
            var json = BackupCodec.BuildJson(workoutDtos, pinDtos, DateTimeOffset.UtcNow);
            await _files.WriteTextAsync(uri, json);
            Preferences.Default.Set(PrefKeyLastBackupUtc, DateTimeOffset.UtcNow.ToString("O"));
            Preferences.Default.Set(PrefKeyLastError, "");
            return (true, "Backup saved.");
        }
        catch (Exception ex)
        {
            var msg = "Backup failed: " + ex.Message;
            Preferences.Default.Set(PrefKeyLastError, msg);
            return (false, msg);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void OnDataChanged()
    {
        if (!HasTarget) return;
        if (Volatile.Read(ref _suppress) > 0) return;
        EnsureSubscribed();
        var cts = new CancellationTokenSource();
        var prev = Interlocked.Exchange(ref _debounceCts, cts);
        prev?.Cancel();
        prev?.Dispose();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(Debounce, cts.Token);
                await BackupNowAsync();
            }
            catch (OperationCanceledException) { }
            catch { /* never block/crash UI */ }
        });
    }

    public async Task FlushPendingAsync()
    {
        var cts = Interlocked.Exchange(ref _debounceCts, null);
        if (cts is not null)
        {
            cts.Cancel();
            cts.Dispose();
        }
        if (!HasTarget) return;
        try { await BackupNowAsync(); } catch { }
    }

    public async Task MaybePromptRestoreOnLaunchAsync(Page page)
    {
        if (_restorePromptChecked) return;
        _restorePromptChecked = true;
        if (Preferences.Default.Get(PrefKeyRestorePromptAnswered, false)) return;

        try { await _workouts.LoadAsync(); await _pins.LoadAsync(); } catch { }
        if (_workouts.Workouts.Count > 0 || _pins.Pins.Count > 0)
        {
            Preferences.Default.Set(PrefKeyRestorePromptAnswered, true);
            return;
        }

        var restore = await page.DisplayAlertAsync("Restore backup?", "No workouts or pins found on this device. Restore from a backup?", "Restore", "Not now");
        Preferences.Default.Set(PrefKeyRestorePromptAnswered, true);
        if (!restore) return;

        await RestoreFromPickerAsync(page, isLaunchPrompt: true);
    }

    public async Task RestoreFromPickerAsync(Page page, bool isLaunchPrompt = false)
    {
        if (_files is null)
        {
            await page.DisplayAlertAsync("Restore unavailable", "Backup is not available on this device.", "OK");
            return;
        }

        var pick = await _files.PickOpenDocumentAsync();
        if (!pick.Ok || string.IsNullOrWhiteSpace(pick.Uri))
            return;

        string json;
        try
        {
            json = await _files.ReadTextAsync(pick.Uri);
        }
        catch (Exception ex)
        {
            await page.DisplayAlertAsync("Restore failed", "Could not read backup file: " + ex.Message, "OK");
            return;
        }

        var parsed = BackupCodec.ParseAndValidate(json);
        if (!parsed.Ok || parsed.Document is null)
        {
            await page.DisplayAlertAsync("Restore failed", parsed.Error ?? "Backup file is invalid.", "OK");
            return;
        }

        await _workouts.LoadAsync();
        await _pins.LoadAsync();
        var currentWorkouts = _workouts.Workouts.Count;
        var currentPins = _pins.Pins.Count;
        var backupWorkouts = parsed.Document.Workouts.Count;
        var backupPins = parsed.Document.Pins.Count;

        if (currentWorkouts > 0 || currentPins > 0)
        {
            var confirm = await page.DisplayAlertAsync(
                "Replace current data?",
                $"Current on this device: {currentWorkouts} workout(s), {currentPins} pin(s).\nBackup file: {backupWorkouts} workout(s), {backupPins} pin(s).\n\nCurrent data will be replaced. A local copy will be saved before replacing.",
                "Replace",
                "Cancel");
            if (!confirm) return;

            try
            {
                await SaveLocalRestoreCopyAsync();
            }
            catch (Exception ex)
            {
                await page.DisplayAlertAsync("Restore failed", "Could not save local copy before restore: " + ex.Message, "OK");
                return;
            }
        }

        try
        {
            await ApplyRestoreAsync(parsed.Document);
        }
        catch (Exception ex)
        {
            await page.DisplayAlertAsync("Restore failed", "Could not restore backup: " + ex.Message, "OK");
            return;
        }

        var setAuto = await page.DisplayAlertAsync("Restore complete", $"Restored {backupWorkouts} workout(s) and {backupPins} pin(s). Set auto backup to this file?", "Set auto backup", "Not now");
        if (setAuto)
        {
            Preferences.Default.Set(PrefKeyUri, pick.Uri);
            Preferences.Default.Set(PrefKeyName, pick.DisplayName ?? "aeon-backup.json");
            Preferences.Default.Set(PrefKeyLastError, "");
        }
    }

    private async Task ApplyRestoreAsync(BackupDocument doc)
    {
        var workouts = doc.Workouts.Select(w => new Workout
        {
            Id = string.IsNullOrWhiteSpace(w.Id) ? Guid.NewGuid().ToString("N") : w.Id,
            Name = w.Name ?? "",
            Meta = w.Meta ?? "",
            CreatedUtc = w.CreatedUtc,
            UpdatedUtc = w.UpdatedUtc,
            Entries = (w.Entries ?? new List<BackupWorkoutEntry>()).Select(e => new WorkoutEntry
            {
                RefType = e.RefType ?? WorkoutEntry.RefComplex,
                RefId = e.RefId,
                NameSnapshot = e.NameSnapshot ?? "",
                Prescription = e.Prescription ?? "",
            }).ToList()
        }).ToList();

        var pins = (doc.Pins ?? new List<PinEntry>()).Select(p => new PinEntry
        {
            Type = p.Type ?? "",
            Id = p.Id.Clone(),
            Name = p.Name ?? ""
        }).ToList();

        Interlocked.Increment(ref _suppress);
        try
        {
            await _workouts.ReplaceAllAsync(workouts);
            await _pins.ReplaceAllAsync(pins);
        }
        finally
        {
            Interlocked.Decrement(ref _suppress);
        }
    }

    private async Task SaveLocalRestoreCopyAsync()
    {
        var workouts = await _workouts.SnapshotAsync();
        var pins = await _pins.SnapshotAsync();
        var json = BackupCodec.BuildJson(workouts.Select(ToBackupWorkout), pins, DateTimeOffset.UtcNow);
        var dir = FileSystem.AppDataDirectory;
        var name = "pre-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
        var path = Path.Combine(dir, name);
        await File.WriteAllTextAsync(path, json);
    }

    private static BackupWorkout ToBackupWorkout(Workout w) => new()
    {
        Id = w.Id,
        Name = w.Name ?? "",
        Meta = w.Meta ?? "",
        CreatedUtc = w.CreatedUtc,
        UpdatedUtc = w.UpdatedUtc,
        Entries = (w.Entries ?? new List<WorkoutEntry>()).Select(e => new BackupWorkoutEntry
        {
            RefType = e.RefType ?? "",
            RefId = e.RefId,
            NameSnapshot = e.NameSnapshot ?? "",
            Prescription = e.Prescription ?? "",
        }).ToList()
    };

    private static string? Normalize(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
