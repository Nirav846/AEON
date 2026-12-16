using Aeon.Data;

namespace Aeon.App.Models;

// Non-browse display rows. Browse rows (Sport/Role/Category/Idea) live in
// Aeon.Data.BrowseModels so the browse query can be shared and tested without MAUI.

public sealed record SearchRow(Complex Complex, string MatchedIn);

// --- Conditioning ---
// Conditioning is a genuinely different shape from Complex: no role, no category,
// no focus, no execution, no equipment. These rows mirror what the schema actually
// has, so the browse axis is Sport -> Modality -> Protocol rather than the Complex
// Sport -> Role -> Category -> Idea.

// ConditioningSportRow/ModalityRow moved to Aeon.Data (ConditioningBrowseQuery.cs) for shared pure query/tests.


public sealed record ProtocolRow(ConditioningProtocol Protocol, bool IsAlsoSuit = false, string? AlsoSuitsNote = null, bool IsPinned = false)
{
    public bool ShowAlsoSuits => IsAlsoSuit && !string.IsNullOrWhiteSpace(AlsoSuitsNote);

    /// <summary>
    /// Targets are free-form and context-dependent on modality (pace km/h, watts,
    /// seconds, grade, load, belt instruction), so the raw string is shown verbatim
    /// and no unit label is invented. An empty string or a literal '-' still means
    /// "no target set", so it renders as prose rather than looking like a data
    /// error - every conditioning record now carries a real target, but the marker
    /// is kept so a future no-target record degrades gracefully.
    /// </summary>
    public string TargetSummary
    {
        get
        {
            var m = Clean(Protocol.MaleTarget);
            var f = Clean(Protocol.FemaleTarget);
            if (m is null && f is null) return "No targets set";
            if (m is null) return $"F: {f}";
            if (f is null) return $"M: {m}";
            return $"M: {m}   ·   F: {f}";
        }
    }

    public static string? Clean(string? raw)
        => string.IsNullOrWhiteSpace(raw) || raw.Trim() == "-" ? null : raw.Trim();
}