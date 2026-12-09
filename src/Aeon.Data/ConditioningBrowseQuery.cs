namespace Aeon.Data;

public sealed record ConditioningSportRow(string Name, int PrimaryCount, int AlsoCount = 0)
{
    public int ProtocolCount => PrimaryCount + AlsoCount;
    public string CountLabel => AlsoCount > 0
        ? $"{PrimaryCount} + {AlsoCount} also"
        : $"{PrimaryCount} protocols";
}

public sealed record ConditioningModalityRow(string Modality, int PrimaryCount, int AlsoCount = 0)
{
    public int ProtocolCount => PrimaryCount + AlsoCount;
    public string CountLabel => AlsoCount > 0
        ? $"{PrimaryCount} + {AlsoCount} also"
        : $"{PrimaryCount} protocols";
}

public sealed record ConditioningProtocolItem(ConditioningProtocol Protocol, bool IsAlsoSuit = false, string? AlsoSuitsNote = null)
{
    public bool ShowAlsoSuits => IsAlsoSuit && !string.IsNullOrWhiteSpace(AlsoSuitsNote);
}

/// <summary>Pure browse/query logic over conditioning protocols. Shared by app pages and tests.
/// No UI, no IO, no mutation.</summary>
public static class ConditioningBrowseQuery
{
    public static IReadOnlyList<ConditioningSportRow> Sports(IEnumerable<ConditioningProtocol> protocols)
    {
        var all = protocols?.ToList() ?? new List<ConditioningProtocol>();
        return all
            .Select(p => p.Sport)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .Select(sport =>
            {
                var primary = all.Count(p => IsPrimaryForSport(p, sport));
                var also = all.Count(p => IsAlsoForSport(p, sport));
                return new ConditioningSportRow(sport, primary, also);
            })
            .OrderBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<ConditioningModalityRow> Modalities(IEnumerable<ConditioningProtocol> protocols, string sport)
    {
        var all = protocols?.ToList() ?? new List<ConditioningProtocol>();
        var relevant = all.Where(p => IsPrimaryForSport(p, sport) || IsAlsoForSport(p, sport)).ToList();
        return relevant
            .Select(p => p.Modality)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct(StringComparer.Ordinal)
            .Select(modality =>
            {
                var primary = relevant.Count(p => IsPrimaryForSport(p, sport) && string.Equals(p.Modality, modality, StringComparison.Ordinal));
                var also = relevant.Count(p => IsAlsoForSport(p, sport) && string.Equals(p.Modality, modality, StringComparison.Ordinal));
                return new ConditioningModalityRow(modality, primary, also);
            })
            .OrderBy(r => r.Modality, StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<ConditioningProtocolItem> Protocols(IEnumerable<ConditioningProtocol> protocols, string sport, string modality)
    {
        var all = protocols?.ToList() ?? new List<ConditioningProtocol>();
        var relevant = all
            .Where(p => string.Equals(p.Modality, modality, StringComparison.Ordinal)
                && (IsPrimaryForSport(p, sport) || IsAlsoForSport(p, sport)))
            .ToList();

        var primary = relevant
            .Where(p => IsPrimaryForSport(p, sport))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => new ConditioningProtocolItem(p));

        var also = relevant
            .Where(p => IsAlsoForSport(p, sport))
            .OrderBy(p => p.Name, StringComparer.Ordinal)
            .Select(p => new ConditioningProtocolItem(p, IsAlsoSuit: true, AlsoSuitsNote: AlsoNote(p)));

        return primary
            .Concat(also)
            .GroupBy(r => r.Protocol.Id)
            .Select(g => g.First())
            .ToList();
    }

    private static bool IsPrimaryForSport(ConditioningProtocol p, string sport)
        => string.Equals(p.Sport, sport, StringComparison.Ordinal);

    private static bool IsAlsoForSport(ConditioningProtocol p, string sport)
    {
        if (string.Equals(p.Sport, sport, StringComparison.Ordinal)) return false;
        if (string.Equals(sport, "Universal", StringComparison.Ordinal)) return false;
        if (string.Equals(p.Sport, "Universal", StringComparison.Ordinal)) return true;
        return p.AlsoSuits?.Contains(sport, StringComparer.Ordinal) ?? false;
    }

    private static string AlsoNote(ConditioningProtocol p)
        => string.Equals(p.Sport, "Universal", StringComparison.Ordinal)
            ? "Universal"
            : $"Also suits - from {p.Sport}";
}
