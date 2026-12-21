namespace Aeon.Data;

/// <summary>Pure week-selection helper for program v2. No UI, no IO.</summary>
public static class ProgramWeekSelection
{
    public static int Normalize(int? week, int weekCount)
    {
        if (weekCount <= 0) return 1;
        if (!week.HasValue) return 1;
        if (week.Value < 1) return 1;
        if (week.Value > weekCount) return weekCount;
        return week.Value;
    }

    public static int ClampIndex(int? week, int weekCount)
    {
        if (weekCount <= 0) return 0;
        return Normalize(week, weekCount) - 1;
    }

    public static string Label(Program? program, int? week)
    {
        var count = program?.Weeks?.Count ?? 0;
        var normalized = Normalize(week, count > 0 ? count : 1);
        if (count <= 0) return $"Week {normalized}";
        var w = program!.Weeks!.FirstOrDefault(x => x.Week == normalized) ?? program.Weeks![ClampIndex(normalized, count)];
        var name = string.IsNullOrWhiteSpace(w.Label) ? $"Week {normalized}" : w.Label.Trim();
        return $"Wk {normalized} {name}";
    }
}
