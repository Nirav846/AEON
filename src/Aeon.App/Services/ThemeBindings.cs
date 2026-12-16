using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Aeon.App.Services;

internal static class ThemeBindings
{
    /// <summary>Theme-aware semantic colors resolved from the app resource dictionary.
    /// Keys are lint-checked by ThemeLintTests; missing key means a broken resource dictionary.</summary>
    internal static Color ThemeColor(string key)
        => Application.Current?.Resources.TryGetValue(key, out var v) == true && v is Color c
            ? c
            : throw new InvalidOperationException($"Missing color resource '{key}'.");

    internal static void BindThemeColor(BindableObject target, BindableProperty property, string lightKey, string darkKey)
        => target.SetAppThemeColor(property, ThemeColor(lightKey), ThemeColor(darkKey));

    internal static void BindThemeBrush(BindableObject target, BindableProperty property, string lightKey, string darkKey)
        => target.SetAppTheme<Brush>(property, new SolidColorBrush(ThemeColor(lightKey)), new SolidColorBrush(ThemeColor(darkKey)));

    /// <summary>Theme-aware image source. Files are MAUI image resources, so an SVG
    /// named search_light.svg is referenced here as search_light.png.</summary>
    public static void BindThemeImage(BindableObject target, BindableProperty property, string lightFile, string darkFile)
        => target.SetAppTheme<ImageSource>(property, ImageSource.FromFile(lightFile), ImageSource.FromFile(darkFile));

    public static void BindPinImage(ToolbarItem item, bool pinned)
        => item.SetAppTheme<ImageSource>(ToolbarItem.IconImageSourceProperty,
            ImageSource.FromFile(pinned ? "pin_filled_light.png" : "pin_outline_light.png"),
            ImageSource.FromFile(pinned ? "pin_filled_dark.png" : "pin_outline_dark.png"));
}