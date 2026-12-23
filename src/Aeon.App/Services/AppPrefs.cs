using Microsoft.Maui.Storage;

namespace Aeon.App.Services;

/// <summary>Adapts MAUI Preferences to the preferences interface used by Aeon.Data.</summary>
internal sealed class AppPrefs : Aeon.Data.IPreferences
{
    public static readonly AppPrefs Instance = new();

    public string Get(string key, string defaultValue = "") => Preferences.Default.Get(key, defaultValue);
    public void Set(string key, string value) => Preferences.Default.Set(key, value);
    public void Remove(string key) => Preferences.Default.Remove(key);
    public void Clear() => Preferences.Default.Clear();
    public bool ContainsKey(string key) => Preferences.Default.ContainsKey(key);
}
