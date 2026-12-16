namespace Aeon.Data;

public enum ThemeChoice
{
    System = 0,
    Light = 1,
    Dark = 2,
}

public static class ThemeChoiceParser
{
    public const string PreferenceKey = "app_theme";

    public static ThemeChoice Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ThemeChoice.System;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "system" => ThemeChoice.System,
            "light" => ThemeChoice.Light,
            "dark" => ThemeChoice.Dark,
            _ => ThemeChoice.System,
        };
    }

    public static string ToStorageValue(ThemeChoice choice) => choice switch
    {
        ThemeChoice.Light => "light",
        ThemeChoice.Dark => "dark",
        _ => "system",
    };
}
