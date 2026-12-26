namespace Aeon.Data;

/// <summary>Shared also-suits rule for browse queries. Pure, no IO, no mutation.</summary>
public static class AlsoSuitsRule
{
    public static bool AppliesTo(string homeSport, IReadOnlyCollection<string>? alsoSuits, string targetSport)
    {
        if (string.Equals(homeSport, targetSport, StringComparison.Ordinal)) return false;
        // Keep ConditioningBrowseQuery behavior: Universal target never receives also rows.
        if (string.Equals(targetSport, "Universal", StringComparison.Ordinal)) return false;
        if (string.Equals(homeSport, "Universal", StringComparison.Ordinal)) return true;
        return alsoSuits?.Contains(targetSport, StringComparer.Ordinal) ?? false;
    }

    public static string Note(string homeSport)
        => string.Equals(homeSport, "Universal", StringComparison.Ordinal)
            ? "Universal"
            : $"Also suits - from {homeSport}";

    /// <summary>The same label, without naming a sport the user has hidden.</summary>
    public static string? Note(string homeSport, string? note, IPreferences prefs)
        => note is not null && SportVisibility.IsSportHidden(prefs, homeSport) ? "Also suits" : note;
}
