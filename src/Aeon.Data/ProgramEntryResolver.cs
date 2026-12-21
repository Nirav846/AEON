namespace Aeon.Data;

/// <summary>Resolves a program entry against the current bundle. Pure, no UI, no IO.</summary>
public static class ProgramEntryResolver
{
    public static ResolvedProgramEntry Resolve(Bundle? bundle, ProgramEntry? entry, Program? program = null, int? week = null)
    {
        if (entry is null)
        {
            return new ResolvedProgramEntry("", 0, "Unavailable", "not in the current bundle", "", null, null, null, null, null, false, false, null, null);
        }

        var kind = entry.Kind ?? string.Empty;
        var rx = EffectiveRx(program, entry, week);
        var note = entry.Note;
        var section = entry.Section;
        var rest = entry.Rest;

        if (string.Equals(kind, "exercise", StringComparison.Ordinal))
        {
            var name = string.IsNullOrWhiteSpace(entry.Name) ? "Exercise" : entry.Name.Trim();
            return new ResolvedProgramEntry(kind, 0, name, "Exercise", rx, note, null, null, null, null, true, false, rest, section);
        }

        if (string.Equals(kind, "complex", StringComparison.Ordinal))
        {
            var complexes = bundle?.Complexes ?? (IReadOnlyList<Complex>)Array.Empty<Complex>();
            var entryId = entry.Id ?? 0;
            var (complex, redirected) = ComplexResolver.Resolve(complexes, bundle?.ComplexRedirects, entryId);
            if (complex is null)
            {
                return new ResolvedProgramEntry(kind, entryId, "Unavailable", "not in the current bundle", rx, note, null, null, null, null, false, false, rest, section);
            }

            var meta = $"{complex.Sport} · {complex.Role} · {complex.Category}";
            return new ResolvedProgramEntry(kind, entryId, complex.Name, meta, rx, note, complex, null, complex.Id, null, true, redirected, rest, section);
        }

        if (string.Equals(kind, "conditioning", StringComparison.Ordinal))
        {
            var entryId = entry.Id ?? 0;
            var conditioning = (bundle?.Conditioning ?? (IReadOnlyList<ConditioningProtocol>)Array.Empty<ConditioningProtocol>())
                .FirstOrDefault(c => c.Id == entryId);
            if (conditioning is null)
            {
                return new ResolvedProgramEntry(kind, entryId, "Unavailable", "not in the current bundle", rx, note, null, null, null, null, false, false, rest, section);
            }

            var meta = $"{conditioning.Sport} · {conditioning.Modality} · {conditioning.WorkToRest}";
            return new ResolvedProgramEntry(kind, entryId, conditioning.Name, meta, rx, note, null, conditioning, null, conditioning.Id, true, false, rest, section);
        }

        return new ResolvedProgramEntry(kind, entry.Id ?? 0, "Unavailable", "not in the current bundle", rx, note, null, null, null, null, false, false, rest, section);
    }

    public static string EffectiveRx(Program? program, ProgramEntry? entry, int? week)
    {
        if (entry is null) return string.Empty;
        var fallback = entry.Rx?.Trim() ?? string.Empty;
        var waveKey = entry.Wave;
        if (string.IsNullOrWhiteSpace(waveKey) || program?.Waves is null || program.Waves.Count == 0)
        {
            return fallback;
        }

        var wave = program.Waves.FirstOrDefault(w => string.Equals(w.Key, waveKey, StringComparison.Ordinal));
        if (wave?.Weeks is null || wave.Weeks.Count == 0)
        {
            return fallback;
        }

        var weekCount = program.Weeks?.Count > 0 ? program.Weeks.Count : wave.Weeks.Count;
        var idx = ProgramWeekSelection.ClampIndex(week, weekCount);
        if (idx < 0 || idx >= wave.Weeks.Count) return fallback;
        var text = wave.Weeks[idx];
        return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
    }
}

public sealed record ResolvedProgramEntry(
    string Kind,
    int RefId,
    string Name,
    string Meta,
    string Rx,
    string? Note,
    Complex? Complex,
    ConditioningProtocol? Protocol,
    int? ComplexId,
    int? ConditioningId,
    bool Found,
    bool Redirected,
    string? Rest = null,
    string? Section = null)
{
    // Back-compat for existing callers.
    public int Id => RefId;
}
