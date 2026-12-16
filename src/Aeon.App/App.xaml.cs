using Aeon.Data;
using Aeon.App.Services;
using Microsoft.Maui.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		ApplySavedTheme();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());
		window.Created += (_, _) =>
		{
			try
			{
				var backup = Current?.Handler?.MauiContext?.Services.GetService<BackupService>();
				backup?.EnsureSubscribed();
			}
			catch { }
		};
		window.Stopped += async (_, _) =>
		{
			try
			{
				var backup = Current?.Handler?.MauiContext?.Services.GetService<BackupService>();
				if (backup is not null)
				{
					await backup.FlushPendingAsync();
				}
			}
			catch { }
		};
		return window;
	}

	private void ApplySavedTheme()
	{
		var choice = ThemeChoiceParser.Parse(Preferences.Default.Get(ThemeChoiceParser.PreferenceKey, "system"));
		UserAppTheme = choice switch
		{
			ThemeChoice.Light => AppTheme.Light,
			ThemeChoice.Dark => AppTheme.Dark,
			_ => AppTheme.Unspecified,
		};
	}
}
