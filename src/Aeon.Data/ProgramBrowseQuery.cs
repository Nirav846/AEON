namespace Aeon.Data;

/// <summary>Grouped browse rows for programs. Pure, no UI, no IO.</summary>
public static class ProgramBrowseQuery
{
    public static IReadOnlyList<ProgramGroup> Groups(IEnumerable<Program>? programs, IReadOnlyList<PinEntry>? pins = null)
    {
        var all = (programs ?? Array.Empty<Program>()).Where(p => p is not null).Select(p=>p!).ToList();
        var pinned = all.Where(p => PinRules.IsProgramPinned(pins, p, all)).ToList();
        var rest = all.Where(p => !PinRules.IsProgramPinned(pins, p, all)).ToList();

        var groups = rest
            .GroupBy(p => GroupHeader(p.Sport, p.Role), StringComparer.Ordinal)
            .OrderBy(g => SportOrdinal(FirstSport(g)), StringComparer.Ordinal)
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new ProgramGroup(
                g.Key,
                g.Select(p => new ProgramRow(
                        p,
                        DaysLabel(p.Sessions?.Count ?? 0),
                        GoalsLabel(p.Goals),
                        p.Sessions?.Sum(s => s?.Entries?.Count ?? 0) ?? 0,
                        false))
                    .OrderBy(r => RoleSortKey(r.Program?.Role), StringComparer.Ordinal)
                    .ThenBy(r => r.Program?.Sessions?.Count ?? 0)
                    .ThenBy(r => r.Program?.Name ?? string.Empty, StringComparer.Ordinal)
                    .ToList()))
            .ToList();

        if (pinned.Count > 0)
        {
            groups.Insert(0, new ProgramGroup("Pinned", pinned
                .OrderBy(p => p.Name ?? string.Empty, StringComparer.Ordinal)
                .Select(p => new ProgramRow(p, DaysLabel(p.Sessions?.Count ?? 0), GoalsLabel(p.Goals), p.Sessions?.Sum(s => s?.Entries?.Count ?? 0) ?? 0, true))
                .ToList()));
        }
        return groups;
    }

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
}

public sealed record ProgramGroup(string Header, IReadOnlyList<ProgramRow> Items) : IReadOnlyList<ProgramRow>
{
    public ProgramRow this[int index] => Items[index];
    public int Count => Items.Count;
    public IEnumerator<ProgramRow> GetEnumerator() => Items.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed record ProgramRow(Program Program, string DaysLabel, string GoalsLabel, int EntryCount, bool IsPinned = false)
{
    public string Subtitle => string.IsNullOrWhiteSpace(GoalsLabel) ? DaysLabel : $"{DaysLabel} · {GoalsLabel}";
}
