using Android.Content;
using Android.Provider;
using Aeon.App.Services;
using Microsoft.Maui.ApplicationModel;

namespace Aeon.App;

public sealed class BackupFileService : IBackupFileService
{
    public async Task<BackupFilePickResult> PickCreateDestinationAsync(string suggestedName)
    {
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/json");
        intent.PutExtra(Intent.ExtraTitle, suggestedName);

        var result = await MainActivity.StartForResultAsync(intent, MainActivity.RequestCreateBackupDocument);
        return HandlePickResult(result, takeWrite: true);
    }

    public async Task<BackupFilePickResult> PickOpenDocumentAsync()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/json");
        intent.PutExtra(Intent.ExtraLocalOnly, false);

        var result = await MainActivity.StartForResultAsync(intent, MainActivity.RequestOpenBackupDocument);
        return HandlePickResult(result, takeWrite: false);
    }

    private static BackupFilePickResult HandlePickResult(ActivityResult result, bool takeWrite)
    {
        if (result.ResultCode != Android.App.Result.Ok || result.Data?.Data is not Android.Net.Uri uri)
        {
            return new BackupFilePickResult(false, null, null, "No file selected.");
        }

        var flags = result.Data.Flags & (ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
        if (flags == 0)
        {
            flags = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        }

        try
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            resolver.TakePersistableUriPermission(uri, flags);
        }
        catch (Exception ex) when (ex is Java.Lang.SecurityException or InvalidOperationException or ArgumentException)
        {
            // Continue if provider did not grant persistable permission; runtime access may still work now.
        }

        var displayName = GetDisplayName(uri);
        return new BackupFilePickResult(true, uri.ToString(), displayName, null);
    }

    public Task WriteTextAsync(string uri, string content)
    {
        return Task.Run(() =>
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            var parsed = Android.Net.Uri.Parse(uri) ?? throw new InvalidOperationException("Backup location is invalid.");
            using var stream = resolver.OpenOutputStream(parsed, "wt")
                ?? throw new InvalidOperationException("Could not open backup file for writing.");
            using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(content);
            writer.Flush();
            stream.Flush();
        });
    }

    public Task<string> ReadTextAsync(string uri)
    {
        return Task.Run(() =>
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            var parsed = Android.Net.Uri.Parse(uri) ?? throw new InvalidOperationException("Backup file location is invalid.");
            using var stream = resolver.OpenInputStream(parsed)
                ?? throw new InvalidOperationException("Could not open backup file.");
            using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        });
    }

    public bool CanWriteToUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        try
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            var parsed = Android.Net.Uri.Parse(uri);
            if (parsed is null) return false;
            var persisted = resolver.PersistedUriPermissions;
            if (persisted is not null)
            {
                foreach (var p in persisted)
                {
                    if (p.Uri?.ToString() == parsed.ToString() && p.IsWritePermission)
                        return true;
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    public void ReleasePersistedPermission(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return;
        try
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            var parsed = Android.Net.Uri.Parse(uri);
            if (parsed is null) return;
            var persisted = resolver.PersistedUriPermissions;
            if (persisted is null) return;
            foreach (var p in persisted)
            {
                if (p.Uri?.ToString() != parsed.ToString()) continue;
                var flags = ActivityFlags.GrantReadUriPermission;
                if (p.IsWritePermission) flags |= ActivityFlags.GrantWriteUriPermission;
                resolver.ReleasePersistableUriPermission(parsed, flags);
            }
        }
        catch
        {
            // ignore
        }
    }

    private static string? GetDisplayName(Android.Net.Uri uri)
    {
        try
        {
            var resolver = Platform.CurrentActivity?.ContentResolver ?? global::Android.App.Application.Context.ContentResolver!;
            using var cursor = resolver.Query(uri, new[] { OpenableColumns.DisplayName }, null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                var index = cursor.GetColumnIndex(OpenableColumns.DisplayName);
                if (index >= 0) return cursor.GetString(index);
            }
        }
        catch
        {
        }
        return uri.LastPathSegment;
    }
}
