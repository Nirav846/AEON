namespace Aeon.Data;

public static class GlobalSearchKind
{
    public const string Complex = "complex";
    public const string Conditioning = "conditioning";
    public const string Program = "program";
    public const string DayWorkout = "day_workout";
    public const string CareCard = "care_card";
}

public sealed record GlobalSearchHit(
    string Kind,
    string Key,
    string Title,
    string Subtitle,
    string MatchedIn,
    int Score,
    int? ComplexId = null,
    int? ConditioningId = null,
    int? ProgramId = null,
    int? DayWorkoutId = null,
    string? CareCardId = null);

public sealed record GlobalSearchGroup(
    string Kind,
    string Label,
    int TotalCount,
    IReadOnlyList<GlobalSearchHit> Items)
{
    public bool HasMore => TotalCount > Items.Count;
    public string Header => $"{Label} ({TotalCount})";
}

public sealed record GlobalSearchResult(IReadOnlyList<GlobalSearchGroup> Groups)
{
    public static GlobalSearchResult Empty { get; } = new(Array.Empty<GlobalSearchGroup>());
    public bool IsEmpty => Groups.Count == 0;
    public int TotalCount => Groups.Sum(g => g.TotalCount);
}
