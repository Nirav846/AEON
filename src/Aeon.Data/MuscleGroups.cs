namespace Aeon.Data;

/// <summary>Plain muscle filters derived from a complex's muscle list.</summary>
public static class MuscleGroups
{
    // Only the first muscles count: the list is written primary first, and
    // later entries are mostly stabilisers that would match every filter.
    private const int Primary = 3;

    private static readonly (string Group, string[] Words)[] Map =
    {
        ("Chest", new[] { "pector", "chest" }),
        ("Back", new[] { "latissimus", "lats", "rhomboid", "trapezius", "teres", "upper back" }),
        ("Shoulders", new[] { "deltoid", "shoulder", "rotator cuff", "serratus" }),
        ("Biceps", new[] { "biceps", "brachialis" }),
        ("Triceps", new[] { "triceps" }),
        ("Forearm & grip", new[] { "forearm", "grip", "wrist", "finger", "brachioradialis" }),
        ("Quads", new[] { "quadriceps", "quads" }),
        ("Hamstrings", new[] { "hamstring" }),
        ("Glutes", new[] { "glute" }),
        ("Calves", new[] { "calves", "calf", "soleus", "gastrocnemius", "achilles" }),
        ("Groin", new[] { "adductor" }),
        ("Core", new[] { "abdominis", "oblique", "core", "trunk", "spinal", "quadratus" }),
    };

    public static IReadOnlyList<string> For(string? muscles)
    {
        var first = (muscles ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(Primary)
            // "biceps femoris" is a hamstring, not an arm muscle.
            .Select(m => m.ToLowerInvariant().Replace("biceps femoris", "hamstring"))
            .ToList();

        return Map.Where(g => first.Any(m => g.Words.Any(w => m.Contains(w, StringComparison.Ordinal))))
            .Select(g => g.Group).ToList();
    }

    /// <summary>Filters worth showing for a list, with how many items each holds.
    /// Empty when a filter would not narrow anything.</summary>
    public static IReadOnlyList<(string Group, int Count)> Choices(IEnumerable<string?> muscleLists)
    {
        var lists = muscleLists.Select(For).ToList();
        if (lists.Count < 6) return Array.Empty<(string, int)>();

        var found = Map.Select(g => (g.Group, Count: lists.Count(l => l.Contains(g.Group))))
            .Where(g => g.Count >= 2 && g.Count < lists.Count)
            .ToList();
        return found.Count >= 2 ? found : Array.Empty<(string, int)>();
    }
}
