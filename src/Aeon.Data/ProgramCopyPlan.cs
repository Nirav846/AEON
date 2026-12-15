namespace Aeon.Data;

/// <summary>Builds editable workout plans from a program. Pure, no UI, no IO.</summary>
public static class ProgramCopyPlan
{
    public static ProgramCopyResult ForSession(Program? program, int sessionIndex, Bundle? bundle, IEnumerable<string>? existingWorkoutNames)
        => ForSessions(program, bundle, existingWorkoutNames, sessionIndex is >= 0 && sessionIndex < (program?.Sessions?.Count ?? 0)
            ? new[] { sessionIndex }
            : Array.Empty<int>());

    public static ProgramCopyResult ForProgram(Program? program, Bundle? bundle, IEnumerable<string>? existingWorkoutNames)
    {
        var count = program?.Sessions?.Count ?? 0;
        var indexes = Enumerable.Range(0, count).ToList();
        return ForSessions(program, bundle, existingWorkoutNames, indexes);
    }

    private static ProgramCopyResult ForSessions(Program? program, Bundle? bundle, IEnumerable<string>? existingWorkoutNames, IReadOnlyList<int> sessionIndexes)
    {
        var used = new HashSet<string>(existingWorkoutNames?.Where(n => !string.IsNullOrWhiteSpace(n)) ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var workouts = new List<WorkoutPlan>();
        var skipped = 0;

        if (program is null)
        {
            return new ProgramCopyResult(workouts, skipped);
        }

        foreach (var index in sessionIndexes)
        {
            if (index < 0 || index >= (program.Sessions?.Count ?? 0))
            {
                continue;
            }

            var session = program.Sessions![index];
            var baseName = $"{program.Name} - {session.Name}";
            var name = UniqueName(baseName, used);
            used.Add(name);

            var meta = $"From program: {program.Name}. {session.Focus ?? string.Empty}".TrimEnd();
            var entries = new List<WorkoutPlanEntry>();
            foreach (var entry in session.Entries ?? new List<ProgramEntry>())
            {
                var resolved = ProgramEntryResolver.Resolve(bundle, entry);
                if (!resolved.Found)
                {
                    skipped++;
                    continue;
                }

                entries.Add(new WorkoutPlanEntry(
                    resolved.Kind,
                    resolved.Id,
                    resolved.Name,
                    BuildRx(entry)));
            }

            workouts.Add(new WorkoutPlan(name, meta, entries));
        }

        return new ProgramCopyResult(workouts, skipped);
    }

    internal static string BuildRx(ProgramEntry entry)
    {
        var rx = entry.Rx?.Trim() ?? string.Empty;
        var note = entry.Note?.Trim();
        return string.IsNullOrWhiteSpace(note) ? rx : $"{rx} - {note}";
    }

    internal static string UniqueName(string baseName, ISet<string> usedNames)
    {
        if (!usedNames.Contains(baseName))
        {
            return baseName;
        }

        var n = 2;
        while (true)
        {
            var candidate = $"{baseName} ({n})";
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
