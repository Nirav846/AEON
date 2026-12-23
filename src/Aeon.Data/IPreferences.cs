namespace Aeon.Data;

/// <summary>
/// Minimal preferences abstraction for pure data layer.
/// The MAUI app provides an implementation wrapping Preferences.Default.
/// </summary>
public interface IPreferences
{
    string Get(string key, string defaultValue = "");
    void Set(string key, string value);
    void Remove(string key);
    void Clear();
    bool ContainsKey(string key);
}