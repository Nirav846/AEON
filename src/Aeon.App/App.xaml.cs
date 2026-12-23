using Aeon.Data;
using Aeon.App.Services;
using Aeon.App.Resources.Styles;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Aeon.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		ApplySavedTheme();
		// Load Styles after the dark palette is finalized. Styles.xaml uses
		// AppThemeBinding + StaticResource, so its color values are resolved when
		// this dictionary is constructed; applying True black after that would only
		// mutate dictionary keys, not the already-resolved bindings.
		Resources.MergedDictionaries.Add(new Styles());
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
		ApplyTrueBlackPalette(choice);
		UserAppTheme = choice switch
		{
			ThemeChoice.Light => AppTheme.Light,
			ThemeChoice.Dark or ThemeChoice.TrueBlack => AppTheme.Dark,
			_ => AppTheme.Unspecified,
		};
	}

	internal static void ApplyTrueBlackPalette(ThemeChoice choice)
	{
		// AppThemeBinding resolves StaticResource values when a page loads.
		// True black uses Dark mode but swaps the dark semantic palette keys to
		// pure-black values before the first window is created. This is least-risk
		// and keeps XAML/theme lint unchanged; switching to/from True black needs restart.
		var sourceSuffix = choice == ThemeChoice.TrueBlack ? "TrueBlack" : "Dark";
		var keys = new[]
		{
			"PageBackground",
			"Surface",
			"SurfaceAlt",
			"TextPrimary",
			"TextSecondary",
			"TextOnAccent",
			"Border",
			"Accent",
			"SuccessText",
			"Danger",
		};

		foreach (var key in keys)
		{
			var sourceKey = key + sourceSuffix;
			var darkKey = key + "Dark";
			if (Current?.Resources.TryGetValue(sourceKey, out var value) == true && value is Color color)
			{
				Current.Resources[darkKey] = color;
			}
		}
	}
}
