namespace Aeon.Data;

/// <summary>Resolves a program entry against the current bundle. Pure, no UI, no IO.</summary>
public static class ProgramEntryResolver
{
    public static ResolvedProgramEntry Resolve(Bundle? bundle, ProgramEntry? entry)
    {
        if (entry is null)
        {
            return new ResolvedProgramEntry("", 0, "Unavailable", "not in the current bundle", "", null, null, null, false, false);
        }

        var kind = entry.Kind ?? string.Empty;
        var rx = entry.Rx ?? string.Empty;
        var note = entry.Note;

        if (string.Equals(kind, "complex", StringComparison.Ordinal))
        {
            var complexes = bundle?.Complexes ?? (IReadOnlyList<Complex>)Array.Empty<Complex>();
            var (complex, redirected) = ComplexResolver.Resolve(complexes, bundle?.ComplexRedirects, entry.Id);
            if (complex is null)
            {
                return new ResolvedProgramEntry(kind, entry.Id, "Unavailable", "not in the current bundle", rx, note, null, null, false, false);
            }

            var meta = $"{complex.Sport} · {complex.Role} · {complex.Category}";
            return new ResolvedProgramEntry(kind, entry.Id, complex.Name, meta, rx, note, complex, null, true, redirected);
        }

        if (string.Equals(kind, "conditioning", StringComparison.Ordinal))
        {
            var protocol = (bundle?.Conditioning ?? new List<ConditioningProtocol>())
                .FirstOrDefault(p => p.Id == entry.Id);
            if (protocol is null)
            {
                return new ResolvedProgramEntry(kind, entry.Id, "Unavailable", "not in the current bundle", rx, note, null, null, false, false);
            }

            var meta = $"{protocol.Sport} · {protocol.Modality} · {protocol.WorkToRest}";
            return new ResolvedProgramEntry(kind, entry.Id, protocol.Name, meta, rx, note, null, protocol, true, false);
        }

        return new ResolvedProgramEntry(kind, entry.Id, "Unavailable", "not in the current bundle", rx, note, null, null, false, false);
    }
}

public sealed record ResolvedProgramEntry(
    string Kind,
    int Id,
    string Name,
    string Meta,
    string Rx,
    string? Note,
    Complex? Complex,
    ConditioningProtocol? Protocol,
    bool Found,
    bool Redirected);
