using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Microsoft.Maui.ApplicationModel;

namespace Aeon.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    internal const int RequestCreateBackupDocument = 9001;
    internal const int RequestOpenBackupDocument = 9002;

    private static TaskCompletionSource<ActivityResult>? _pending;

    internal static Task<ActivityResult> StartForResultAsync(Intent intent, int requestCode)
    {
        if (Platform.CurrentActivity is not MainActivity activity)
        {
            throw new InvalidOperationException("No active MainActivity.");
        }

        var tcs = new TaskCompletionSource<ActivityResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var prev = Interlocked.Exchange(ref _pending, tcs);
        prev?.TrySetResult(new ActivityResult(Result.Canceled, null));

        try
        {
            activity.StartActivityForResult(intent, requestCode);
        }
        catch
        {
            Interlocked.CompareExchange(ref _pending, null, tcs);
            throw;
        }

        return tcs.Task;
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode != RequestCreateBackupDocument && requestCode != RequestOpenBackupDocument)
        {
            return;
        }

        var tcs = Interlocked.Exchange(ref _pending, null);
        tcs?.TrySetResult(new ActivityResult(resultCode, data));
    }
}

internal sealed record ActivityResult(Result ResultCode, Intent? Data);
