using Aeon.Data;
using Microsoft.Maui.Storage;

namespace Aeon.App.Services;

/// <summary>
/// Adapter wrapping MAUI's Preferences.Default to implement Aeon.Data.IPreferences.
/// Keeps the data layer pure (no MAUI dependency) while the app provides the implementation.
/// </summary>
public sealed class PreferencesAdapter : Aeon.Data.IPreferences
{
    public string Get(string key, string defaultValue = "")
        => Preferences.Default.Get(key, defaultValue);

    public void Set(string key, string value)
        => Preferences.Default.Set(key, value);

    public void Remove(string key)
        => Preferences.Default.Remove(key);

    public void Clear()
        => Preferences.Default.Clear();

    public bool ContainsKey(string key)
        => Preferences.Default.ContainsKey(key);
}