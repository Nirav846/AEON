using Aeon.App.Pages;
using Aeon.App.Services;
using Aeon.Data;

namespace Aeon.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton<BundleFetcher>();
		builder.Services.AddSingleton<BundleService>();
		builder.Services.AddSingleton<Aeon.Data.IPreferences, PreferencesAdapter>();
		// First user-authored data in the app: loaded once, saved on every edit.
		builder.Services.AddSingleton<WorkoutStore>();
		builder.Services.AddSingleton(new PinStore(FileSystem.AppDataDirectory));
		builder.Services.AddSingleton(new FlagStore(FileSystem.AppDataDirectory));
#if ANDROID
		builder.Services.AddSingleton<IBackupFileService, BackupFileService>();
#endif
		builder.Services.AddSingleton<BackupService>();
		builder.Services.AddTransient<SportsPage>();
		builder.Services.AddTransient<ConditioningPage>();
		builder.Services.AddTransient<ProgramsPage>();
		builder.Services.AddTransient<CarePage>();
		builder.Services.AddTransient<SearchPage>();
		builder.Services.AddTransient<WorkoutsPage>();

		return builder.Build();
	}
}