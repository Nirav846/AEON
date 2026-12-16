using Aeon.Data;
using Microsoft.Maui.Storage;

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
		return new Window(new AppShell());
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
