namespace Aeon.Data;

/// <summary>Pure rules for Programs screen group collapse state. No UI, no IO.</summary>
public static class GroupCollapse
{
    public const string PinnedHeader = "Pinned";

    public static bool DefaultExpanded(string header, bool isAllSelection)
    {
        if (string.Equals(header, PinnedHeader, StringComparison.Ordinal)) return true;
        return !isAllSelection;
    }

    public static bool Resolve(string header, bool isAllSelection, IReadOnlyDictionary<string, bool>? overrides)
    {
        if (overrides is not null && overrides.TryGetValue(header, out var expanded)) return expanded;
        return DefaultExpanded(header, isAllSelection);
    }

    public static string DisplayHeader(string header, int count) => $"{header} ({count})";

    public static string Chevron(bool expanded) => expanded ? "\u25BE" : "\u25B8";
}
