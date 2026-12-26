namespace Aeon.Data;

/// <summary>Pure browse/query logic over bundle complexes. Shared by the app pages
/// and by tests. No UI, no IO, no mutation.</summary>
public static class BrowseQuery
{
    public static IReadOnlyList<SportRow> Sports(IEnumerable<Complex> complexes)
    {
        var all = complexes?.ToList() ?? new List<Complex>();
        return all
            .Select(c => c.Sport)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .Select(sport =>
            {
                var primary = all.Count(c => string.Equals(c.Sport, sport, StringComparison.Ordinal));
                var also = all.Count(c => AlsoSuitsRule.AppliesTo(c.Sport, c.AlsoSuits, sport));
                return new SportRow(sport, primary, also);
            })
            .OrderBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Sports with visibility filtering applied.</summary>
    public static IReadOnlyList<SportRow> Sports(IEnumerable<Complex> complexes, IPreferences prefs)
        => SportVisibility.FilterSportRows(prefs, Sports(complexes));

    public static IReadOnlyList<RoleRow> Roles(IEnumerable<Complex> complexes, string sport)
    {
        var all = complexes?.ToList() ?? new List<Complex>();
        var sportComplexes = all
            .Where(c => string.Equals(c.Sport, sport, StringComparison.Ordinal))
            .ToList();
        var crossSportAlso = all
            .Where(c => AlsoSuitsRule.AppliesTo(c.Sport, c.AlsoSuits, sport))
            .ToList();

        var roles = sportComplexes
            .Select(c => c.Role)
            .Concat(sportComplexes.SelectMany(c => c.AlsoSuitsRoles ?? Enumerable.Empty<string>()))
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Cross-sport also_suits records have unknown role in this sport; only show them
        // under an "All" view (do not include them for a specific role R).
        if (crossSportAlso.Count > 0 && !roles.Contains("All", StringComparer.Ordinal))
        {
            roles.Add("All");
        }

        return roles
            .Select(role =>
            {
                var primary = sportComplexes.Count(c => string.Equals(c.Role, role, StringComparison.Ordinal));
                var alsoRoles = sportComplexes.Count(c =>
                    !string.Equals(c.Role, role, StringComparison.Ordinal)
                    && Contains(c.AlsoSuitsRoles, role));
                var alsoCross = string.Equals(role, "All", StringComparison.Ordinal) ? crossSportAlso.Count : 0;
                return new RoleRow(role, primary, alsoRoles + alsoCross);
            })
            .OrderBy(r => string.Equals(r.Role, "All", StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(r => r.Role, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Roles with visibility filtering applied.</summary>
    public static IReadOnlyList<RoleRow> Roles(IEnumerable<Complex> complexes, string sport, IPreferences prefs)
        => SportVisibility.FilterRoleRows(prefs, sport, Roles(complexes, sport));

    public static IReadOnlyList<CategoryRow> Categories(IEnumerable<Complex> complexes, string sport, string role)
    {
        var (primary, also) = SplitForRole(complexes, sport, role);

        var rows = primary
            .Select(c => c.Category)
            .Concat(also.Select(c => c.Category))
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.Ordinal)
            .Select(category => new CategoryRow(
                category,
                primary.Count(c => string.Equals(c.Category, category, StringComparison.Ordinal)),
                also.Count(c => string.Equals(c.Category, category, StringComparison.Ordinal))))
            .ToList();
        return BrowseOrder.Categories(rows.Select(r => r.Category))
            .Select(cat => rows.First(r => string.Equals(r.Category, cat, StringComparison.Ordinal)))
            .ToList();
    }

    /// <summary>Categories with visibility filtering applied.</summary>
    public static IReadOnlyList<CategoryRow> Categories(IEnumerable<Complex> complexes, string sport, string role, IPreferences prefs)
    {
        if (SportVisibility.IsSportHidden(prefs, sport)) return Array.Empty<CategoryRow>();
        if (SportVisibility.IsRoleHidden(prefs, sport, role)) return Array.Empty<CategoryRow>();
        return Categories(complexes, sport, role);
    }

    public static IReadOnlyList<IdeaRow> Ideas(IEnumerable<Complex> complexes, string sport, string role, string category, IReadOnlyList<PinEntry>? pins = null, IReadOnlyDictionary<string, int>? redirects = null)
    {
        var all = complexes?.ToList() ?? new List<Complex>();
        var sportComplexes = all
            .Where(c => string.Equals(c.Sport, sport, StringComparison.Ordinal))
            .ToList();

        var primary = sportComplexes
            .Where(c => string.Equals(c.Role, role, StringComparison.Ordinal)
                && string.Equals(c.Category, category, StringComparison.Ordinal))
            .Select(c => new IdeaRow(c, IsPinned: PinRules.IsComplexPinned(pins, c.Id, redirects)));

        var alsoRoles = sportComplexes
            .Where(c => !string.Equals(c.Role, role, StringComparison.Ordinal)
                && Contains(c.AlsoSuitsRoles, role)
                && string.Equals(c.Category, category, StringComparison.Ordinal))
            .Select(c => new IdeaRow(c, IsAlsoSuit: true, AlsoSuitsNote: $"Also suits - from {c.Role}", IsPinned: PinRules.IsComplexPinned(pins, c.Id, redirects)));

        // Cross-sport also_suits records have unknown role in this sport; include only in "All".
        var alsoCross = string.Equals(role, "All", StringComparison.Ordinal)
            ? all
                .Where(c => AlsoSuitsRule.AppliesTo(c.Sport, c.AlsoSuits, sport)
                    && string.Equals(c.Category, category, StringComparison.Ordinal))
                .Select(c => new IdeaRow(c, IsAlsoSuit: true, AlsoSuitsNote: AlsoSuitsRule.Note(c.Sport), IsPinned: PinRules.IsComplexPinned(pins, c.Id, redirects)))
            : Enumerable.Empty<IdeaRow>();

        var rows = primary
            .Concat(alsoRoles)
            .Concat(alsoCross)
            .GroupBy(r => r.Complex.Id)
            .Select(g => g.First())
            .OrderBy(r => r.Complex.Name, StringComparer.Ordinal)
            .ToList();
        return PinRules.PinnedFirst(rows, r => r.IsPinned);
    }

    /// <summary>Ideas with visibility filtering applied.</summary>
    public static IReadOnlyList<IdeaRow> Ideas(IEnumerable<Complex> complexes, string sport, string role, string category, IPreferences prefs, IReadOnlyList<PinEntry>? pins = null, IReadOnlyDictionary<string, int>? redirects = null)
    {
        if (SportVisibility.IsSportHidden(prefs, sport)) return Array.Empty<IdeaRow>();
        if (SportVisibility.IsRoleHidden(prefs, sport, role)) return Array.Empty<IdeaRow>();
        return Ideas(complexes, sport, role, category, pins, redirects)
            .Select(r => r with { AlsoSuitsNote = AlsoSuitsRule.Note(r.Complex.Sport, r.AlsoSuitsNote, prefs) })
            .ToList();
    }

    private static (List<Complex> Primary, List<Complex> Also) SplitForRole(IEnumerable<Complex> complexes, string sport, string role)
    {
        var all = complexes?.ToList() ?? new List<Complex>();
        var sportComplexes = all
            .Where(c => string.Equals(c.Sport, sport, StringComparison.Ordinal))
            .ToList();

        var primary = sportComplexes
            .Where(c => string.Equals(c.Role, role, StringComparison.Ordinal))
            .ToList();
        var alsoRoles = sportComplexes
            .Where(c => !string.Equals(c.Role, role, StringComparison.Ordinal)
                && Contains(c.AlsoSuitsRoles, role))
            .ToList();
        // Cross-sport also_suits records have unknown role in this sport; include only in "All".
        var alsoCross = string.Equals(role, "All", StringComparison.Ordinal)
            ? all.Where(c => AlsoSuitsRule.AppliesTo(c.Sport, c.AlsoSuits, sport)).ToList()
            : new List<Complex>();

        // Dedupe by Id so a record can never be counted twice.
        var also = alsoRoles
            .Concat(alsoCross)
            .GroupBy(c => c.Id)
            .Select(g => g.First())
            .ToList();
        return (primary, also);
    }

    private static bool Contains(List<string>? values, string expected)
        => values?.Contains(expected, StringComparer.Ordinal) ?? false;
}