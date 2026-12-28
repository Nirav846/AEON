using System.Text.Json.Serialization;

namespace Aeon.Data;

/// <summary>A reference exercise. The first movement is the main one.</summary>
public sealed record LibraryExercise
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("group")] public string Group { get; init; } = "";
    [JsonPropertyName("movements")] public List<string> Movements { get; init; } = new();
    [JsonPropertyName("level")] public string Level { get; init; } = "";
    [JsonPropertyName("muscles")] public string Muscles { get; init; } = "";
    [JsonPropertyName("equipment")] public List<string> Equipment { get; init; } = new();
    [JsonPropertyName("how_to")] public string HowTo { get; init; } = "";
    [JsonPropertyName("easier")] public string Easier { get; init; } = "";
    [JsonPropertyName("harder")] public string Harder { get; init; } = "";
    [JsonPropertyName("why")] public string Why { get; init; } = "";
}

/// <summary>Filtering for the exercise library. An empty filter means "any".</summary>
public static class ExerciseLibrary
{
    public static IReadOnlyList<LibraryExercise> Filter(IEnumerable<LibraryExercise>? entries,
        string? text = null, string? movement = null, string? group = null,
        string? level = null, string? equipment = null)
    {
        if (entries is null) return Array.Empty<LibraryExercise>();
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return entries
            .Where(e => string.IsNullOrEmpty(movement) || e.Movements.Contains(movement))
            .Where(e => string.IsNullOrEmpty(group) || e.Group == group)
            .Where(e => string.IsNullOrEmpty(level) || e.Level == level)
            .Where(e => string.IsNullOrEmpty(equipment) || e.Equipment.Contains(equipment))
            .Where(e => words.All(w => $"{e.Name} {e.Muscles} {string.Join(' ', e.Equipment)}"
                .Contains(w, StringComparison.OrdinalIgnoreCase)))
            // Exercises where the chosen movement is the main one come first.
            .OrderBy(e => !string.IsNullOrEmpty(movement) && e.Movements.FirstOrDefault() != movement)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Distinct filter choices present in the data, sorted.</summary>
    public static IReadOnlyList<string> Choices(IEnumerable<LibraryExercise>? entries,
        Func<LibraryExercise, IEnumerable<string>> pick)
        => (entries ?? Enumerable.Empty<LibraryExercise>()).SelectMany(pick)
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

    public static LibraryExercise? Find(IEnumerable<LibraryExercise>? entries, string? name)
        => entries?.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
}
