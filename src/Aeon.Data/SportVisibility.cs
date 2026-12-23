namespace Aeon.Data;

/// <summary>
/// Sport/role visibility preferences. Pure, no UI, no IO.
/// Stores what is HIDDEN. Default: nothing hidden. New sports/roles appear visible.
/// </summary>
public static class SportVisibility
{
    public const string Prefix = "visibility.";
    public const string SportsKey = Prefix + "hidden_sports";
    public const string RolesKey = Prefix + "hidden_roles"; // format: "Sport|Role"

    /// <summary>Get hidden sports from preferences.</summary>
    public static IReadOnlySet<string> GetHiddenSports(IPreferences prefs)
    {
        var raw = prefs.Get(SportsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw)) return new HashSet<string>(StringComparer.Ordinal);
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Get hidden roles from preferences.</summary>
    public static IReadOnlySet<string> GetHiddenRoles(IPreferences prefs)
    {
        var raw = prefs.Get(RolesKey, string.Empty);
        if (string.IsNullOrWhiteSpace(raw)) return new HashSet<string>(StringComparer.Ordinal);
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Save hidden sports to preferences.</summary>
    public static void SaveHiddenSports(IPreferences prefs, IReadOnlySet<string> hidden)
    {
        var csv = string.Join(',', hidden.OrderBy(x => x, StringComparer.Ordinal));
        prefs.Set(SportsKey, csv);
    }

    /// <summary>Save hidden roles to preferences.</summary>
    public static void SaveHiddenRoles(IPreferences prefs, IReadOnlySet<string> hidden)
    {
        var csv = string.Join(',', hidden.OrderBy(x => x, StringComparer.Ordinal));
        prefs.Set(RolesKey, csv);
    }

    /// <summary>Check if a sport is hidden.</summary>
    public static bool IsSportHidden(IPreferences? prefs, string sport)
        => prefs is not null && GetHiddenSports(prefs).Contains(sport);

    /// <summary>Check if a role is hidden. Role "All" is never offered as a toggle.</summary>
    public static bool IsRoleHidden(IPreferences? prefs, string sport, string role)
    {
        if (string.Equals(role, "All", StringComparison.Ordinal)) return false;
        return prefs is not null && GetHiddenRoles(prefs).Contains($"{sport}|{role}");
    }

    /// <summary>Check if a complex is visible under the given sport/role with visibility applied.</summary>
    public static bool IsComplexVisible(IPreferences? prefs, Complex complex, string targetSport, string targetRole)
    {
        // Hidden sport: its own records disappear; also_suits can keep it visible under OTHER sports
        if (IsSportHidden(prefs, complex.Sport))
        {
            // If this is the complex's own sport, it's hidden
            if (string.Equals(complex.Sport, targetSport, StringComparison.Ordinal)) return false;
            // If it's an also_suits record for the target sport, it can be visible
            // (the browse queries already handle this via AlsoSuitsRule)
        }

        // Hidden role: records belonging only to that role disappear
        if (IsRoleHidden(prefs, complex.Sport, complex.Role))
        {
            if (string.Equals(complex.Sport, targetSport, StringComparison.Ordinal)
                && string.Equals(complex.Role, targetRole, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Check if a conditioning protocol is visible under the given sport.</summary>
    public static bool IsConditioningVisible(IPreferences? prefs, ConditioningProtocol protocol, string targetSport)
    {
        if (IsSportHidden(prefs, protocol.Sport))
        {
            if (string.Equals(protocol.Sport, targetSport, StringComparison.Ordinal)) return false;
            // also_suits handled by caller
        }
        return true;
    }

    /// <summary>Check if a program is visible under the given sport/role.</summary>
    public static bool IsProgramVisible(IPreferences? prefs, Program program, string targetSport, string targetRole)
    {
        if (IsSportHidden(prefs, program.Sport))
        {
            if (string.Equals(program.Sport, targetSport, StringComparison.Ordinal)) return false;
        }
        if (IsRoleHidden(prefs, program.Sport, program.Role))
        {
            if (string.Equals(program.Sport, targetSport, StringComparison.Ordinal)
                && string.Equals(program.Role, targetRole, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Check if a day workout is visible. Workouts without sports are always visible.
    /// With sports: hide only if ALL its sports are hidden.</summary>
    public static bool IsDayWorkoutVisible(IPreferences? prefs, DayWorkout workout)
    {
        var sports = workout.Sports;
        if (sports is null || sports.Count == 0) return true;
        return sports.Any(s => !IsSportHidden(prefs, s));
    }

    /// <summary>Get visible sports for day workout sport chips (excludes hidden).</summary>
    public static IReadOnlyList<string> GetVisibleDayWorkoutSports(IPreferences? prefs, DayWorkout workout)
    {
        var sports = workout.Sports;
        if (sports is null || sports.Count == 0) return new[] { AllKey };
        var visible = sports.Where(s => !IsSportHidden(prefs, s)).ToList();
        // If all hidden, fall back to showing All (which will show nothing)
        return visible.Count > 0 ? visible : new[] { AllKey };
    }

    /// <summary>Filter sport chips for ProgramsPage - hide hidden sports from the dropdown.</summary>
    public static IReadOnlyList<BrowseChip> FilterSportOptions(IPreferences? prefs, IReadOnlyList<BrowseChip> options)
    {
        if (options.Count == 0 || prefs is null) return options;
        var hiddenSports = GetHiddenSports(prefs);
        var hiddenRoles = GetHiddenRoles(prefs);

        var filtered = new List<BrowseChip>();
        // Always keep "All"
        filtered.Add(options.First(o => string.Equals(o.Key, AllKey, StringComparison.Ordinal)));

        foreach (var opt in options.Skip(1))
        {
            // Key format: "Sport" or "Sport · Role"
            var parts = opt.Key.Split(" · ", 2, StringSplitOptions.None);
            var sport = parts[0];
            var role = parts.Length > 1 ? parts[1] : "All";

            if (hiddenSports.Contains(sport)) continue;
            if (!string.Equals(role, "All", StringComparison.Ordinal) && hiddenRoles.Contains($"{sport}|{role}")) continue;

            filtered.Add(opt);
        }
        return filtered;
    }

    /// <summary>Filter sport chips for Complexes/Conditioning/Care search results etc.</summary>
    public static IReadOnlyList<SportRow> FilterSportRows(IPreferences? prefs, IReadOnlyList<SportRow> rows)
        => prefs is null ? rows : rows.Where(r => !IsSportHidden(prefs, r.Name)).ToList();

    /// <summary>Filter role rows for a sport.</summary>
    public static IReadOnlyList<RoleRow> FilterRoleRows(IPreferences? prefs, string sport, IReadOnlyList<RoleRow> rows)
    {
        if (prefs is null) return rows;
        var hiddenRoles = GetHiddenRoles(prefs);
        return rows.Where(r =>
            string.Equals(r.Role, "All", StringComparison.Ordinal) ||
            !hiddenRoles.Contains($"{sport}|{r.Role}")).ToList();
    }

    /// <summary>Filter conditionings sport rows.</summary>
    public static IReadOnlyList<ConditioningSportRow> FilterConditioningSportRows(IPreferences? prefs, IReadOnlyList<ConditioningSportRow> rows)
        => prefs is null ? rows : rows.Where(r => !IsSportHidden(prefs, r.Name)).ToList();

    /// <summary>True when the complex still has at least one visible home: its own
    /// sport and role, a visible also-suits sport, or a visible also-suits role.</summary>
    public static bool IsComplexVisibleAnywhere(IPreferences? prefs, Complex complex)
    {
        var sportHidden = IsSportHidden(prefs, complex.Sport);
        if (!sportHidden && !IsRoleHidden(prefs, complex.Sport, complex.Role)) return true;
        if (complex.AlsoSuits?.Any(s => !IsSportHidden(prefs, s)) == true) return true;
        return !sportHidden
            && complex.AlsoSuitsRoles?.Any(r => !IsRoleHidden(prefs, complex.Sport, r)) == true;
    }

    /// <summary>True when the protocol's own sport or an also-suits sport is visible.</summary>
    public static bool IsConditioningVisibleAnywhere(IPreferences? prefs, ConditioningProtocol protocol)
        => !IsSportHidden(prefs, protocol.Sport)
            || protocol.AlsoSuits?.Any(s => !IsSportHidden(prefs, s)) == true;

    /// <summary>Sports and their named roles found in the bundle. Universal is always
    /// visible and role "All" is not a toggle, so neither is listed.</summary>
    public static IReadOnlyList<(string Sport, IReadOnlyList<string> Roles)> Catalog(Bundle? bundle)
    {
        if (bundle is null) return Array.Empty<(string, IReadOnlyList<string>)>();
        var pairs = (bundle.Complexes ?? new()).Select(c => (c.Sport, c.Role))
            .Concat((bundle.Programs ?? new()).Select(p => (p.Sport, p.Role)))
            .Concat((bundle.Conditioning ?? new()).Select(p => (p.Sport, Role: AllKey)))
            .Concat((bundle.DayWorkouts ?? new()).SelectMany(w => (w.Sports ?? new()).Select(s => (Sport: s, Role: AllKey))))
            .Where(x => !string.IsNullOrWhiteSpace(x.Sport) && x.Sport != "Universal");
        return pairs.GroupBy(x => x.Sport, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, (IReadOnlyList<string>)g.Select(x => x.Role)
                .Where(r => !string.IsNullOrWhiteSpace(r) && r != AllKey)
                .Distinct(StringComparer.Ordinal).OrderBy(r => r, StringComparer.Ordinal).ToList()))
            .ToList();
    }

    public const string AllKey = "All";

    /// <summary>Normalize a saved selection against current visible options.</summary>
    public static string NormalizeSelection(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        if (options.Count == 0) return AllKey;
        if (options.Any(c => string.Equals(c.Key, selectedKey?.Trim(), StringComparison.Ordinal)))
            return selectedKey!.Trim();
        return options[0].Key;
    }

    /// <summary>Normalize a saved sport selection against visible sport rows.</summary>
    public static string NormalizeSportSelection(string? selectedKey, IReadOnlyList<SportRow> rows)
    {
        if (rows.Count == 0) return AllKey;
        if (rows.Any(r => string.Equals(r.Name, selectedKey?.Trim(), StringComparison.Ordinal)))
            return selectedKey!.Trim();
        return AllKey; // "All" is always available implicitly
    }

    /// <summary>Normalize a saved role selection against visible role rows.</summary>
    public static string NormalizeRoleSelection(string? selectedKey, IReadOnlyList<RoleRow> rows)
    {
        if (rows.Count == 0) return "All";
        if (rows.Any(r => string.Equals(r.Role, selectedKey?.Trim(), StringComparison.Ordinal)))
            return selectedKey!.Trim();
        return "All";
    }

    /// <summary>Normalize a saved conditioning sport selection.</summary>
    public static string NormalizeConditioningSportSelection(string? selectedKey, IReadOnlyList<ConditioningSportRow> rows)
    {
        if (rows.Count == 0) return AllKey;
        if (rows.Any(r => string.Equals(r.Name, selectedKey?.Trim(), StringComparison.Ordinal)))
            return selectedKey!.Trim();
        return AllKey;
    }

    /// <summary>Normalize a day workout muscle group selection.</summary>
    public static string NormalizeDayMuscleSelection(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        if (options.Count == 0) return AllKey;
        if (options.Any(c => string.Equals(c.Key, selectedKey?.Trim(), StringComparison.Ordinal)))
            return selectedKey!.Trim();
        return options[0].Key;
    }

    /// <summary>Get the "Show all" message for empty screens.</summary>
    public const string EmptyScreenMessage = "Nothing to show. Check Settings > Sports and roles.";
}