using Aeon.App.Services;

namespace Aeon.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		ThemeBindings.BindThemeImage(ComplexesTab, ShellContent.IconProperty, "tab_complexes_light.png", "tab_complexes_dark.png");
		ThemeBindings.BindThemeImage(ConditioningTab, ShellContent.IconProperty, "tab_conditioning_light.png", "tab_conditioning_dark.png");
		ThemeBindings.BindThemeImage(ProgramsTab, ShellContent.IconProperty, "tab_programs_light.png", "tab_programs_dark.png");
		ThemeBindings.BindThemeImage(CareShellContent, ShellContent.IconProperty, "care_light.png", "care_dark.png");
	}
}
