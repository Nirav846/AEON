namespace Aeon.Data;

public static class BrowseOrder
{
    private static readonly string[] CategorySequence =
        ["Multi", "Primer", "Core", "Knee Dom", "Hip Dom", "Push", "Pull"];

    public static IOrderedEnumerable<string> Categories(IEnumerable<string> categories)
        => categories
            .Distinct()
            .OrderBy(c => Array.IndexOf(CategorySequence, c))
            .ThenBy(c => c, StringComparer.Ordinal);

    public static IOrderedEnumerable<string> Roles(IEnumerable<string> roles)
        => roles
            .Distinct()
            .OrderBy(r => string.Equals(r, "All", StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(r => r, StringComparer.Ordinal);
}
