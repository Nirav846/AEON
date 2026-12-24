using System.Text;

namespace Aeon.Data;

public static class ClipboardTextFormatter
{
    public static string ForDayWorkout(DayWorkout workout, string? sport = null,
        IReadOnlySet<string>? hiddenSports = null)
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
                foreach (var tweak in DayWorkoutSportNotes.TweakLines(ex, sport, hiddenSports))
                {
                    sb.AppendLine("   " + tweak);
                }
            }
        }
        return sb.ToString().TrimEnd();
    }

    public static string ForProgramDay(Program program, ProgramSession session, Bundle? bundle, int? week = null)
    {
        var sb = new StringBuilder();
        var title = $"{program?.Name ?? ""} - {session?.Name ?? ""}".Trim();
        sb.AppendLine(title);
        if (program?.Weeks is { Count: > 0 })
        {
            sb.AppendLine(ProgramWeekSelection.Label(program, week));
        }
        if (!string.IsNullOrWhiteSpace(program?.Progression))
        {
            sb.AppendLine($"Progression: {program!.Progression!.Trim()}");
        }
        if (program?.WeekRules is { Count: > 0 })
        {
            sb.AppendLine("Week rules:");
            foreach (var rule in program.WeekRules)
            {
                if (!string.IsNullOrWhiteSpace(rule)) sb.AppendLine($"- {rule.Trim()}");
            }
        }
        var entries = session?.Entries ?? new List<ProgramEntry>();
        var n = 1;
        string? currentSection = null;
        foreach (var entry in entries)
        {
            var resolved = ProgramEntryResolver.Resolve(bundle, entry, program, week);
            var section = (entry.Section ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(section) && !string.Equals(section, currentSection, StringComparison.Ordinal))
            {
                sb.AppendLine($"[{section}]");
                currentSection = section;
            }
            sb.AppendLine(FormatLine(n++, resolved.Name, resolved.Rx, resolved.Rest, resolved.Note));
        }
        return sb.ToString().TrimEnd();
    }

    public static string ForProgram(Program program, Bundle? bundle, int? week = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine(program?.Name?.Trim() ?? string.Empty);
        if (program?.Weeks is { Count: > 0 })
        {
            sb.AppendLine(ProgramWeekSelection.Label(program, week));
        }
        if (program?.WeekRules is { Count: > 0 })
        {
            sb.AppendLine("Week rules:");
            foreach (var rule in program.WeekRules)
            {
                if (!string.IsNullOrWhiteSpace(rule)) sb.AppendLine($"- {rule.Trim()}");
            }
        }
        var sessions = program?.Sessions ?? new List<ProgramSession>();
        for (var i = 0; i < sessions.Count; i++)
        {
            var s = sessions[i];
            if (i > 0) sb.AppendLine();
            sb.AppendLine($"Day {i + 1}: {s?.Name ?? ""}".TrimEnd());
            var entries = s?.Entries ?? new List<ProgramEntry>();
            string? currentSection = null;
            var n = 1;
            foreach (var e in entries)
            {
                var resolved = ProgramEntryResolver.Resolve(bundle, e, program, week);
                var section = (e.Section ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(section) && !string.Equals(section, currentSection, StringComparison.Ordinal))
                {
                    sb.AppendLine($"[{section}]");
                    currentSection = section;
                }
                var name = resolved.Found ? resolved.Name : "Unavailable";
                sb.AppendLine(FormatLine(n++, name, resolved.Rx, resolved.Rest, resolved.Note));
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
            var dose = item.Dose.Trim();
            // "as written" means the complex itself carries the prescription;
            // repeating it on the copy adds noise, so leave the dose off.
            sb.AppendLine(string.Equals(dose, "as written", StringComparison.OrdinalIgnoreCase)
                ? $"{i + 1}. {name}"
                : $"{i + 1}. {name} - {dose}");
            if (!string.IsNullOrWhiteSpace(item.Cue))
            {
                sb.AppendLine("   " + item.Cue!.Trim());
            }
            var parts = new List<string>();
            var tag = CareTagText(item.Tag);
            if (tag.Length > 0) parts.Add(tag);
            var equipment = CareEquipmentText(item.Equipment);
            if (equipment.Length > 0) parts.Add(equipment);
            if (parts.Count > 0)
            {
                sb.AppendLine("   " + string.Join(", ", parts));
            }
        }
    }

    private static string CareTagText(string? tag)
        => tag?.Trim().ToLowerInvariant() switch
        {
            "dynamic" => "Dynamic",
            "static" => "Static",
            "early" => "Early",
            "build" => "Build",
            "full" => "Full",
            _ => tag?.Trim() ?? string.Empty,
        };

    private static string CareEquipmentText(string? equipment)
        => equipment?.Trim().ToLowerInvariant() switch
        {
            "no_equip" => "no equipment",
            "gym" => "gym",
            _ => equipment?.Trim() ?? string.Empty,
        };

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
