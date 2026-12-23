namespace Aeon.Data;

/// <summary>
/// Sport-specific tweak lines for one day-workout exercise. Pure logic shared by
/// the detail page and the clipboard formatter so both show the same lines for a
/// selected sport.
/// </summary>
public static class DayWorkoutSportNotes
{
    public const string AllKey = "All";

    private static readonly string[] SportOrder = { "Tennis", "Pickleball", "Badminton" };

    /// <summary>
    /// Returns "Sport: note" lines in fixed sport order for All, or only the
    /// selected sport's line, or nothing when there are no notes for that sport.
    /// </summary>
    public static IReadOnlyList<string> TweakLines(DayWorkoutExercise? exercise, string? selectedSport,
        IReadOnlySet<string>? hiddenSports = null)
    {
        var notes = exercise?.SportNotes;
        if (notes is null || notes.Count == 0) return Array.Empty<string>();

        var sport = (selectedSport ?? string.Empty).Trim();
        var isAll = string.IsNullOrWhiteSpace(sport) ||
                    string.Equals(sport, AllKey, StringComparison.OrdinalIgnoreCase);

        var keys = isAll
            ? SportOrder
            : SportOrder.Where(k => string.Equals(k, sport, StringComparison.OrdinalIgnoreCase)).ToArray();

        var lines = new List<string>();
        foreach (var key in keys)
        {
            if (hiddenSports?.Contains(key) == true) continue;
            if (!notes.TryGetValue(key, out var text)) continue;
            var value = text?.Trim();
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add($"{key}: {value}");
            }
        }
        return lines;
    }
}
