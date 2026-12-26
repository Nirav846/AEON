namespace Aeon.Data;

/// <summary>Grouped browse rows for programs. Pure, no UI, no IO.</summary>
public static class ProgramBrowseQuery
{
    public const string AllKey = "All";

    public static IReadOnlyList<BrowseChip> Chips(IEnumerable<Program>? programs)
    {
        var all = Normalize(programs);
        var counts = all
            .GroupBy(p => p.Sessions?.Count ?? 0)
            .OrderBy(g => g.Key)
            .ToList();

        var chips = new List<BrowseChip> { new(AllKey, AllKey, all.Count) };
        foreach (var g in counts)
        {
            var days = g.Key;
            var label = days == 1 ? "1 day" : $"{days} days";
            chips.Add(new BrowseChip(days.ToString(), label, g.Count()));
        }
        return chips;
    }

    public static IReadOnlyList<BrowseChip> SportOptions(IEnumerable<Program>? programs)
    {
        var all = Normalize(programs);
        var groups = all
            .GroupBy(p => SportRoleKey(p.Sport, p.Role), StringComparer.Ordinal)
            .Select(g => new { Key = g.Key, Label = g.Key, Count = g.Count(), Sport = g.First().Sport ?? string.Empty, Role = g.First().Role ?? string.Empty })
            .OrderBy(x => x.Sport, StringComparer.Ordinal)
            .ThenBy(x => RoleSortKey(x.Role), StringComparer.Ordinal)
            .ThenBy(x => x.Label, StringComparer.Ordinal)
            .ToList();

        var options = new List<BrowseChip> { new(AllKey, AllKey, all.Count) };
        foreach (var g in groups)
        {
            options.Add(new BrowseChip(g.Key, g.Label, g.Count));
        }
        return options;
    }

    /// <summary>Sport options with visibility filtering applied.</summary>
    public static IReadOnlyList<BrowseChip> SportOptions(IEnumerable<Program>? programs, IPreferences? prefs)
        => SportVisibility.FilterSportOptions(prefs, SportOptions(prefs is null
            ? programs
            // Filter first, so the "All" count matches what is listed.
            : Normalize(programs).Where(p => SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role))));

    public static string SportDropdownLabel(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        var key = NormalizeSelection(selectedKey, options);
        var match = options.FirstOrDefault(o => string.Equals(o.Key, key, StringComparison.Ordinal)) ?? options.First();
        return $"Sport: {match.Label} ({match.Count})";
    }

    public static IReadOnlyList<BrowseChip> DayChipsForSport(IEnumerable<Program>? programs, string? selectedSportKey, IPreferences? prefs = null)
    {
        var all = Normalize(programs);
        var sportOptions = SportOptions(all, prefs);
        var sportKey = NormalizeSelection(selectedSportKey, sportOptions);
        var scoped = IsAll(sportKey)
            ? all.Where(p => prefs == null || SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role)).ToList()
            : all.Where(p => string.Equals(SportRoleKey(p.Sport, p.Role), sportKey, StringComparison.Ordinal)
                && (prefs == null || SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role))).ToList();
        return Chips(scoped);
    }

    public static IReadOnlyList<ProgramGroup> GroupsForSelection(IEnumerable<Program>? programs, string? selectedSportKey, string? selectedDayKey, IPreferences? prefs = null, IReadOnlyList<PinEntry>? pins = null, IReadOnlyDictionary<string, bool>? expandedOverrides = null)
    {
        var all = Normalize(programs);
        var sportOptions = SportOptions(all, prefs);
        var sportKey = NormalizeSelection(selectedSportKey, sportOptions);
        var scoped = IsAll(sportKey)
            ? all.Where(p => prefs == null || SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role)).ToList()
            : all.Where(p => string.Equals(SportRoleKey(p.Sport, p.Role), sportKey, StringComparison.Ordinal)
                && (prefs == null || SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role))).ToList();

        var dayOptions = Chips(scoped);
        var dayKey = NormalizeSelection(selectedDayKey, dayOptions);
        if (IsAll(dayKey))
        {
            return Groups(scoped, prefs, pins, isAllSelection: IsAll(sportKey), expandedOverrides);
        }

        if (!int.TryParse(dayKey.Trim(), out var days)) return Groups(scoped, prefs, pins, isAllSelection: IsAll(sportKey), expandedOverrides);

        var filtered = scoped.Where(p => (p.Sessions?.Count ?? 0) == days).ToList();
        var pinned = filtered.Where(p => PinRules.IsProgramPinned(pins, p, filtered))
            .OrderBy(p => p.Name ?? string.Empty, StringComparer.Ordinal)
            .Select(p => ToRow(p, true))
            .ToList();
        var rest = filtered.Where(p => !PinRules.IsProgramPinned(pins, p, filtered))
            .OrderBy(p => RoleSortKey(p.Role), StringComparer.Ordinal)
            .ThenBy(p => p.Sessions?.Count ?? 0)
            .ThenBy(p => p.Name ?? string.Empty, StringComparer.Ordinal)
            .Select(p => ToRow(p, false))
            .ToList();

        var items = pinned.Concat(rest).ToList();
        var label = days == 1 ? "1 day" : $"{days} days";
        var header = label;
        var expanded = GroupCollapse.Resolve(header, isAllSelection: false, expandedOverrides);
        return items.Count == 0 ? Array.Empty<ProgramGroup>() : new[] { new ProgramGroup(header, items, expanded) };
    }

    /// <summary>Groups (all) with optional visibility filtering.</summary>
    public static IReadOnlyList<ProgramGroup> Groups(IEnumerable<Program>? programs, IPreferences? prefs = null, IReadOnlyList<PinEntry>? pins = null, bool isAllSelection = true, IReadOnlyDictionary<string, bool>? expandedOverrides = null)
    {
        var all = Normalize(programs);
        if (prefs is not null)
        {
            all = all.Where(p => SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role)).ToList();
        }
        var pinned = all.Where(p => PinRules.IsProgramPinned(pins, p, all)).ToList();
        var rest = all.Where(p => !PinRules.IsProgramPinned(pins, p, all)).ToList();

        var groups = rest
            .GroupBy(p => GroupHeader(p.Sport, p.Role), StringComparer.Ordinal)
            .OrderBy(g => SportOrdinal(FirstSport(g)), StringComparer.Ordinal)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new ProgramGroup(
                g.Key,
                g.Select(p => ToRow(p, false))
                    .OrderBy(r => RoleSortKey(r.Program?.Role), StringComparer.Ordinal)
                    .ThenBy(r => r.Program?.Sessions?.Count ?? 0)
                    .ThenBy(r => r.Program?.Name ?? string.Empty, StringComparer.Ordinal)
                    .ToList(),
                GroupCollapse.Resolve(g.Key, isAllSelection, expandedOverrides)))
            .ToList();

        if (pinned.Count > 0)
        {
            groups.Insert(0, new ProgramGroup("Pinned", pinned
                .OrderBy(p => p.Name ?? string.Empty, StringComparer.Ordinal)
                .Select(p => ToRow(p, true))
                .ToList(), isExpanded: true));
        }
        return groups;
    }

    public static string NormalizeSelection(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        if (options.Count == 0) return AllKey;
        if (options.Any(c => string.Equals(c.Key, selectedKey?.Trim(), StringComparison.Ordinal))) return selectedKey!.Trim();
        return options[0].Key;
    }

    internal static string SportRoleKey(string? sport, string? role) => GroupHeader(sport, role);

    public static bool IsAll(string? key)
        => string.IsNullOrWhiteSpace(key) || string.Equals(key.Trim(), AllKey, StringComparison.Ordinal);

    internal static string GroupHeader(string? sport, string? role)
    {
        var s = sport ?? string.Empty;
        var r = role ?? string.Empty;
        return string.Equals(r, "All", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(r)
            ? s
            : $"{s} · {r}";
    }

    internal static string DaysLabel(int count)
        => count == 1 ? "1 day" : $"{count} days a week";

    internal static string GoalsLabel(IReadOnlyList<string>? goals)
        => goals is { Count: > 0 } ? string.Join(" · ", goals) : string.Empty;

    private static string FirstSport(IGrouping<string, Program> group)
        => group.FirstOrDefault()?.Sport ?? string.Empty;

    private static string RoleSortKey(string? role)
        => string.Equals(role, "All", StringComparison.Ordinal) ? string.Empty : role ?? string.Empty;

    private static string SportOrdinal(string sport) => sport; // ordinal by sport name per spec

    private static ProgramRow ToRow(Program p, bool pinned)
        => new(p, DaysLabel(p.Sessions?.Count ?? 0), GoalsLabel(p.Goals), p.Sessions?.Sum(s => s?.Entries?.Count ?? 0) ?? 0, pinned);

    private static List<Program> Normalize(IEnumerable<Program>? programs)
        => (programs ?? Array.Empty<Program>()).Where(p => p is not null).Select(p => p!).ToList();
}

public sealed record ProgramRow(Program Program, string DaysLabel, string GoalsLabel, int EntryCount, bool IsPinned = false)
{
    public string Subtitle => string.IsNullOrWhiteSpace(GoalsLabel) ? DaysLabel : $"{DaysLabel} · {GoalsLabel}";
}