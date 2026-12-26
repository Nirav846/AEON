namespace Aeon.Data;

public static class DayWorkoutBrowseQuery
{
    public const string AllKey = "All";

    private static readonly string[] ChipOrder =
    {
        "Chest",
        "Chest & Triceps",
        "Back",
        "Back & Biceps",
        "Chest & Back",
        "Shoulders",
        "Arms",
        "Arms & Shoulders",
        "Legs",
        "Glutes & Hamstrings",
        "Abs",
        "Upper Body",
        "Full Body",
        "Court",
        "Fat Loss",
        "Conditioning",
    };

    public static IReadOnlyList<BrowseChip> Chips(IEnumerable<DayWorkout>? workouts)
    {
        var all = Normalize(workouts);
        var byGroup = all
            .GroupBy(w => w.MuscleGroup ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var chips = new List<BrowseChip> { new(AllKey, AllKey, all.Count) };

        foreach (var key in ChipOrder)
        {
            if (byGroup.TryGetValue(key, out var count))
            {
                chips.Add(new BrowseChip(key, key, count));
                byGroup.Remove(key);
            }
        }

        foreach (var extra in byGroup.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            chips.Add(new BrowseChip(extra, extra, byGroup[extra]));
        }

        return chips;
    }

    /// <summary>Chips with visibility filtering applied.</summary>
    public static IReadOnlyList<BrowseChip> Chips(IEnumerable<DayWorkout>? workouts, IPreferences prefs)
    {
        var visible = Normalize(workouts).Where(w => SportVisibility.IsDayWorkoutVisible(prefs, w)).ToList();
        var byGroup = visible
            .GroupBy(w => w.MuscleGroup ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var chips = new List<BrowseChip> { new(AllKey, AllKey, visible.Count) };

        foreach (var key in ChipOrder)
        {
            if (byGroup.TryGetValue(key, out var count))
            {
                chips.Add(new BrowseChip(key, key, count));
                byGroup.Remove(key);
            }
        }

        foreach (var extra in byGroup.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            chips.Add(new BrowseChip(extra, extra, byGroup[extra]));
        }

        return chips;
    }

    public static IReadOnlyList<BrowseChip> DropdownOptions(IEnumerable<DayWorkout>? workouts, IPreferences? prefs = null)
        => prefs is null ? Chips(workouts) : Chips(workouts, prefs);

    public static string DropdownButtonLabel(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        var key = NormalizeSelection(selectedKey, options);
        var match = options.FirstOrDefault(o => string.Equals(o.Key, key, StringComparison.Ordinal)) ?? options.First();
        return $"Group: {match.Label} ({match.Count})";
    }

    public static string NormalizeSelection(string? selectedKey, IReadOnlyList<BrowseChip> options)
    {
        if (options.Count == 0) return AllKey;
        if (options.Any(c => string.Equals(c.Key, selectedKey?.Trim(), StringComparison.Ordinal))) return selectedKey!.Trim();
        return options[0].Key;
    }

    public static IReadOnlyList<DayWorkoutGroup> GroupsForSelection(IEnumerable<DayWorkout>? workouts, string? selectedKey, IPreferences? prefs = null, IReadOnlyList<PinEntry>? pins = null, IReadOnlyDictionary<string, bool>? expandedOverrides = null)
    {
        var all = Normalize(workouts);
        if (prefs is not null)
        {
            all = all.Where(w => SportVisibility.IsDayWorkoutVisible(prefs, w)).ToList();
        }

        if (IsAll(selectedKey))
        {
            return Groups(all, prefs, pins, isAllSelection: true, expandedOverrides);
        }

        var key = selectedKey!.Trim();
        var scoped = all
            .Where(w => string.Equals(w.MuscleGroup ?? string.Empty, key, StringComparison.Ordinal))
            .ToList();

        var pinned = scoped.Where(w => PinRules.IsDayWorkoutPinned(pins, w.Id))
            .OrderBy(w => w.Name ?? string.Empty, StringComparer.Ordinal)
            .Select(w => new DayWorkoutRow(w, true));
        var rest = scoped.Where(w => !PinRules.IsDayWorkoutPinned(pins, w.Id))
            .OrderBy(w => w.Name ?? string.Empty, StringComparer.Ordinal)
            .Select(w => new DayWorkoutRow(w, false));

        var items = pinned.Concat(rest).ToList();
        var expanded = GroupCollapse.Resolve(key, isAllSelection: false, expandedOverrides);
        return items.Count == 0 ? Array.Empty<DayWorkoutGroup>() : new[] { new DayWorkoutGroup(key, items, expanded) { IsOnlySelection = true } };
    }

    public static IReadOnlyList<DayWorkoutGroup> Groups(IEnumerable<DayWorkout>? workouts, IPreferences? prefs = null, IReadOnlyList<PinEntry>? pins = null, bool isAllSelection = true, IReadOnlyDictionary<string, bool>? expandedOverrides = null)
    {
        var all = Normalize(workouts);
        if (prefs is not null)
        {
            all = all.Where(w => SportVisibility.IsDayWorkoutVisible(prefs, w)).ToList();
        }

        var pinned = all.Where(w => PinRules.IsDayWorkoutPinned(pins, w.Id)).ToList();
        var rest = all.Where(w => !PinRules.IsDayWorkoutPinned(pins, w.Id)).ToList();

        var groups = rest
            .GroupBy(w => w.MuscleGroup ?? string.Empty, StringComparer.Ordinal)
            .OrderBy(g => MuscleGroupOrder(g.Key))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new DayWorkoutGroup(
                g.Key,
                g.OrderBy(w => w.Name ?? string.Empty, StringComparer.Ordinal)
                 .Select(w => new DayWorkoutRow(w, false))
                 .ToList(),
                GroupCollapse.Resolve(g.Key, isAllSelection, expandedOverrides)))
            .ToList();

        if (pinned.Count > 0)
        {
            var pinnedGroup = new DayWorkoutGroup(
                "Pinned",
                pinned.OrderBy(w => w.Name ?? string.Empty, StringComparer.Ordinal)
                      .Select(w => new DayWorkoutRow(w, true))
                      .ToList(),
                isExpanded: true);
            groups.Insert(0, pinnedGroup);
        }

        return groups;
    }

    public static bool IsAll(string? key)
        => string.IsNullOrWhiteSpace(key) || string.Equals(key.Trim(), AllKey, StringComparison.Ordinal);

    private static List<DayWorkout> Normalize(IEnumerable<DayWorkout>? workouts)
        => (workouts ?? Array.Empty<DayWorkout>()).Where(w => w is not null).Select(w => w!).ToList();

    private static int MuscleGroupOrder(string mg) => mg switch
    {
        "Full Body" => 0,
        "Court" => 1,
        "Fat Loss" => 2,
        "Upper Body" => 3,
        "Chest" => 4,
        "Back" => 5,
        "Chest & Back" => 6,
        "Shoulders" => 7,
        "Arms" => 8,
        "Arms & Shoulders" => 9,
        "Legs" => 10,
        "Abs" => 11,
        "Conditioning" => 12,
        _ => 50
    };
}

public sealed record DayWorkoutRow(DayWorkout Workout, bool IsPinned = false)
{
    public string Name => Workout.Name;
    public string Subtitle => BlockSummary(Workout);
    public static string BlockSummary(DayWorkout w)
    {
        var blocks = w.Blocks?.Count ?? 0;
        var exercises = w.Blocks?.Sum(b => b.Exercises?.Count ?? 0) ?? 0;
        var b = blocks == 1 ? "1 block" : $"{blocks} blocks";
        var e = exercises == 1 ? "1 exercise" : $"{exercises} exercises";
        return $"{b} - {e}";
    }
}
