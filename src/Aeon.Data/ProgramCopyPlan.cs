namespace Aeon.Data;

/// <summary>Builds editable workout plans from a program. Pure, no UI, no IO.</summary>
public static class ProgramCopyPlan
{
    public static ProgramCopyResult ForSession(Program? program, int sessionIndex, Bundle? bundle, IEnumerable<string>? existingWorkoutNames, int? week = null)
        => ForSessions(program, bundle, existingWorkoutNames, sessionIndex is >= 0 && sessionIndex < (program?.Sessions?.Count ?? 0)
            ? new[] { sessionIndex }
            : Array.Empty<int>(), week);

    public static ProgramCopyResult ForProgram(Program? program, Bundle? bundle, IEnumerable<string>? existingWorkoutNames, int? week = null)
    {
        var count = program?.Sessions?.Count ?? 0;
        var indexes = Enumerable.Range(0, count).ToList();
        return ForSessions(program, bundle, existingWorkoutNames, indexes, week);
    }

    private static ProgramCopyResult ForSessions(Program? program, Bundle? bundle, IEnumerable<string>? existingWorkoutNames, IReadOnlyList<int> sessionIndexes, int? week)
    {
        var used = new HashSet<string>(existingWorkoutNames?.Where(n => !string.IsNullOrWhiteSpace(n)) ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var workouts = new List<WorkoutPlan>();
        var skipped = 0;

        if (program is null)
        {
            return new ProgramCopyResult(workouts, skipped);
        }

        var sessions = program.Sessions ?? new List<ProgramSession>();
        var includeProgramName = sessionIndexes.Count > 1;

        foreach (var index in sessionIndexes)
        {
            if (index < 0 || index >= sessions.Count)
            {
                continue;
            }

            var session = sessions[index];
            var baseName = BuildName(program.Name, session.Name, includeProgramName);
            var name = UniqueName(baseName, used);
            used.Add(name);

            var meta = $"From program: {program.Name}. {session.Focus ?? string.Empty}".TrimEnd();
            var entries = new List<WorkoutPlanEntry>();
            foreach (var entry in session.Entries ?? new List<ProgramEntry>())
            {
                var resolved = ProgramEntryResolver.Resolve(bundle, entry, program, week);
                if (!resolved.Found)
                {
                    skipped++;
                    continue;
                }

                var kind = resolved.Kind;
                if (string.Equals(kind, "exercise", StringComparison.Ordinal))
                {
                    entries.Add(new WorkoutPlanEntry("exercise", 0, resolved.Name, BuildRx(program, entry, week)));
                    continue;
                }

                entries.Add(new WorkoutPlanEntry(
                    kind,
                    resolved.RefId,
                    resolved.Name,
                    BuildRx(program, entry, week)));
            }

            workouts.Add(new WorkoutPlan(name, meta, entries));
        }

        return new ProgramCopyResult(workouts, skipped);
    }

    internal static string BuildName(string programName, string sessionName, bool includeProgramName)
    {
        var program = (programName ?? string.Empty).Trim();
        var session = (sessionName ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(program) && !string.IsNullOrWhiteSpace(session))
        {
            return $"{program} - {session}";
        }

        if (!string.IsNullOrWhiteSpace(session)) return session;
        if (!string.IsNullOrWhiteSpace(program)) return program;
        return "Program workout";
    }

    internal static string BuildRx(ProgramEntry entry) => BuildRx(null, entry, null);

    internal static string BuildRx(Program? program, ProgramEntry entry, int? week)
    {
        var rx = ProgramEntryResolver.EffectiveRx(program, entry, week).Trim();
        var note = entry.Note?.Trim();
        return string.IsNullOrWhiteSpace(note) ? rx : $"{rx} - {note}";
    }

    internal static string UniqueName(string baseName, ISet<string> usedNames)
    {
        var name = string.IsNullOrWhiteSpace(baseName) ? "Program workout" : baseName.Trim();
        if (!usedNames.Contains(name))
        {
            return name;
        }

        var n = 2;
        while (true)
        {
            var candidate = $"{name} ({n})";
            if (!usedNames.Contains(candidate))
            {
                return candidate;
            }
            n++;
        }
    }
}

public sealed record ProgramCopyResult(IReadOnlyList<WorkoutPlan> Workouts, int SkippedCount);

public sealed record WorkoutPlan(string Name, string Meta, IReadOnlyList<WorkoutPlanEntry> Entries);

public sealed record WorkoutPlanEntry(string Kind, int RefId, string NameSnapshot, string Rx);
