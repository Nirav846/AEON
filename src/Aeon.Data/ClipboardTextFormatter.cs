using System.Text;

namespace Aeon.Data;

public static class ClipboardTextFormatter
{
    public static string ForDayWorkout(DayWorkout workout)
    {
        if (workout is null) return string.Empty;
        var sb = new StringBuilder();
        sb.AppendLine(workout.Name?.Trim() ?? string.Empty);
        var blocks = workout.Blocks ?? new List<DayWorkoutBlock>();
        var n = 1;
        foreach (var block in blocks)
        {
            var type = (block?.Type ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(type))
            {
                sb.AppendLine($"[{type}]");
            }
            foreach (var ex in block?.Exercises ?? new List<DayWorkoutExercise>())
            {
                if (ex is null) continue;
                sb.AppendLine(FormatLine(n++, ex.Name, ex.Rx, ex.Rest, ex.Note));
            }
        }
        return sb.ToString().TrimEnd();
    }

    public static string ForProgramDay(Program program, ProgramSession session, Bundle? bundle)
    {
        var sb = new StringBuilder();
        var title = $"{program?.Name ?? ""} - {session?.Name ?? ""}".Trim();
        sb.AppendLine(title);
        var entries = session?.Entries ?? new List<ProgramEntry>();
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var resolved = ProgramEntryResolver.Resolve(bundle, e);
            var name = resolved.Found ? resolved.Name : "Unavailable";
            sb.AppendLine(FormatLine(i + 1, name, e.Rx, null, e.Note));
        }
        return sb.ToString().TrimEnd();
    }

    public static string ForProgram(Program program, Bundle? bundle)
    {
        var sb = new StringBuilder();
        sb.AppendLine(program?.Name?.Trim() ?? string.Empty);
        var sessions = program?.Sessions ?? new List<ProgramSession>();
        for (var i = 0; i < sessions.Count; i++)
        {
            var s = sessions[i];
            if (i > 0) sb.AppendLine();
            sb.AppendLine($"Day {i + 1}: {s?.Name ?? ""}".TrimEnd());
            var entries = s?.Entries ?? new List<ProgramEntry>();
            for (var j = 0; j < entries.Count; j++)
            {
                var e = entries[j];
                var resolved = ProgramEntryResolver.Resolve(bundle, e);
                var name = resolved.Found ? resolved.Name : "Unavailable";
                sb.AppendLine(FormatLine(j + 1, name, e.Rx, null, e.Note));
            }
        }
        return sb.ToString().TrimEnd();
    }

    internal static string FormatLine(int number, string? name, string? rx, string? rest, string? note)
    {
        var sb = new StringBuilder();
        sb.Append(number);
        sb.Append(". ");
        sb.Append((name ?? string.Empty).Trim());
        var rxText = (rx ?? string.Empty).Trim();
        if (rxText.Length > 0)
        {
            sb.Append(" - ");
            sb.Append(rxText);
        }
        var restText = (rest ?? string.Empty).Trim();
        if (restText.Length > 0)
        {
            sb.Append(" | Rest: ");
            sb.Append(restText);
        }
        var noteText = (note ?? string.Empty).Trim();
        if (noteText.Length > 0)
        {
            sb.Append(" | Note: ");
            sb.Append(noteText);
        }
        return sb.ToString();
    }
}
