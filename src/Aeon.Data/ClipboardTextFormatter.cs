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

    /// <summary>
    /// Plain-text copy of a whole Care card, in authored section order. Linked
    /// items use the current complex name; unresolved links say "no longer
    /// available" instead of an id. No pain scores, thresholds or timelines.
    /// </summary>
    public static string ForCareCard(CareCard? card, Bundle? bundle)
    {
        if (card is null) return string.Empty;
        var sb = new StringBuilder();
        sb.AppendLine(card.Title.Trim());
        sb.AppendLine(card.Summary.Trim());

        if (card.BackOff is not null)
        {
            sb.AppendLine();
            sb.AppendLine("BACK OFF OR REFER");
            foreach (var line in card.BackOff.ReferIf ?? new List<string>())
            {
                if (!string.IsNullOrWhiteSpace(line)) sb.AppendLine("- " + line.Trim());
            }
            if (!string.IsNullOrWhiteSpace(card.BackOff.Note))
            {
                sb.AppendLine(card.BackOff.Note.Trim());
            }
        }

        var checks = card.Checks ?? new List<string>();
        if (checks.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("CHECKS");
            foreach (var check in checks)
            {
                if (!string.IsNullOrWhiteSpace(check)) sb.AppendLine("- " + check.Trim());
            }
        }

        var swaps = card.Swaps ?? new List<CareSwap>();
        if (swaps.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("SWAPS");
            foreach (var swap in swaps)
            {
                sb.AppendLine($"- {swap.When.Trim()}: {swap.SwapTo.Trim()}");
            }
        }

        AddCareSection(sb, "MOBILITY", card.Mobility, bundle);
        AddCareSection(sb, "STABILITY", card.Stability, bundle);
        AddCareSection(sb, "STRENGTH", card.Strength, bundle);
        return sb.ToString().TrimEnd();
    }

    private static void AddCareSection(StringBuilder sb, string title, IReadOnlyList<CareItem>? items, Bundle? bundle)
    {
        if (items is null || items.Count == 0) return;
        sb.AppendLine();
        sb.AppendLine(title);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var name = item.Name.Trim();
            if (item.ComplexId.HasValue)
            {
                var lookup = CareResolver.LookupComplex(bundle, item.ComplexId.Value);
                name = lookup.Found ? lookup.Name : "no longer available";
            }
            sb.AppendLine($"{i + 1}. {name} - {item.Dose.Trim()}");
            if (!string.IsNullOrWhiteSpace(item.Cue))
            {
                sb.AppendLine("   " + item.Cue!.Trim());
            }
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.Tag)) parts.Add(item.Tag!.Trim());
            if (!string.IsNullOrWhiteSpace(item.Equipment)) parts.Add(item.Equipment!.Trim());
            if (parts.Count > 0)
            {
                sb.AppendLine("   [" + string.Join(" · ", parts) + "]");
            }
        }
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
