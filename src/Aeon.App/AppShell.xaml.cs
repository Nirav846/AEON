using Aeon.App.Services;

namespace Aeon.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		ThemeBindings.BindThemeImage(CareTab, Tab.IconImageSourceProperty, "care_light.png", "care_dark.png");
	}
}
