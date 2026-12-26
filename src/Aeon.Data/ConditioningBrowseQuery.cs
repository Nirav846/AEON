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

public sealed record ConditioningProtocolItem(ConditioningProtocol Protocol, bool IsAlsoSuit = false, string? AlsoSuitsNote = null, bool IsPinned = false)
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

    /// <summary>Sports with visibility filtering applied.</summary>
    public static IReadOnlyList<ConditioningSportRow> Sports(IEnumerable<ConditioningProtocol> protocols, IPreferences prefs)
        => SportVisibility.FilterConditioningSportRows(prefs, Sports(protocols));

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

    /// <summary>Modalities with visibility filtering applied.</summary>
    public static IReadOnlyList<ConditioningModalityRow> Modalities(IEnumerable<ConditioningProtocol> protocols, string sport, IPreferences prefs)
    {
        if (SportVisibility.IsSportHidden(prefs, sport)) return Array.Empty<ConditioningModalityRow>();
        return Modalities(protocols, sport);
    }

    public static IReadOnlyList<ConditioningProtocolItem> Protocols(IEnumerable<ConditioningProtocol> protocols, string sport, string modality, IReadOnlyList<PinEntry>? pins = null)
    {
        var all = protocols?.ToList() ?? new List<ConditioningProtocol>();
        var relevant = all
            .Where(p => string.Equals(p.Modality, modality, StringComparison.Ordinal)
                && (IsPrimaryForSport(p, sport) || IsAlsoForSport(p, sport)))
            .ToList();

        var primary = relevant
            .Where(p => IsPrimaryForSport(p, sport))
            .OrderBy(p => p.Id)
            .Select(p => new ConditioningProtocolItem(p, IsPinned: PinRules.IsConditioningPinned(pins, p.Id)));

        var also = relevant
            .Where(p => IsAlsoForSport(p, sport))
            .OrderBy(p => p.Id)
            .Select(p => new ConditioningProtocolItem(p, IsAlsoSuit: true, AlsoSuitsNote: AlsoSuitsRule.Note(p.Sport), IsPinned: PinRules.IsConditioningPinned(pins, p.Id)));

        return PinRules.PinnedFirst(
            primary.Concat(also).GroupBy(r => r.Protocol.Id).Select(g => g.First()).ToList(),
            r => r.IsPinned);
    }

    /// <summary>Protocols with visibility filtering applied.</summary>
    public static IReadOnlyList<ConditioningProtocolItem> Protocols(IEnumerable<ConditioningProtocol> protocols, string sport, string modality, IPreferences prefs, IReadOnlyList<PinEntry>? pins = null)
    {
        if (SportVisibility.IsSportHidden(prefs, sport)) return Array.Empty<ConditioningProtocolItem>();
        // Filter out protocols whose own sport is hidden
        var all = protocols?.ToList() ?? new List<ConditioningProtocol>();
        var relevant = all
            .Where(p => string.Equals(p.Modality, modality, StringComparison.Ordinal)
                && (IsPrimaryForSport(p, sport) || IsAlsoForSport(p, sport))
                && SportVisibility.IsConditioningVisible(prefs, p, sport))
            .ToList();

        var primary = relevant
            .Where(p => IsPrimaryForSport(p, sport))
            .OrderBy(p => p.Id)
            .Select(p => new ConditioningProtocolItem(p, IsPinned: PinRules.IsConditioningPinned(pins, p.Id)));

        var also = relevant
            .Where(p => IsAlsoForSport(p, sport))
            .OrderBy(p => p.Id)
            .Select(p => new ConditioningProtocolItem(p, IsAlsoSuit: true, AlsoSuitsNote: AlsoSuitsRule.Note(p.Sport, AlsoSuitsRule.Note(p.Sport), prefs), IsPinned: PinRules.IsConditioningPinned(pins, p.Id)));

        return PinRules.PinnedFirst(
            primary.Concat(also).GroupBy(r => r.Protocol.Id).Select(g => g.First()).ToList(),
            r => r.IsPinned);
    }

    private static bool IsPrimaryForSport(ConditioningProtocol p, string sport)
        => string.Equals(p.Sport, sport, StringComparison.Ordinal);

    private static bool IsAlsoForSport(ConditioningProtocol p, string sport)
        => AlsoSuitsRule.AppliesTo(p.Sport, p.AlsoSuits, sport);
}
