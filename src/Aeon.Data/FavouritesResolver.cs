namespace Aeon.Data;

public sealed record FavouriteItem(
    string Kind,
    string Key,
    string Name,
    string Subtitle,
    bool Available,
    int? ComplexId = null,
    int? ConditioningId = null,
    int? ProgramId = null,
    int? DayWorkoutId = null,
    string? WorkoutId = null,
    string? CareCardId = null);

public sealed record FavouriteGroup(string Kind, string Label, IReadOnlyList<FavouriteItem> Items)
{
    public string Header => $"{Label} ({Items.Count})";
}

public sealed record FavouriteWorkoutRef(string Id, string Name);

public static class FavouritesResolver
{
    public static IReadOnlyList<FavouriteGroup> Resolve(Bundle? bundle, IReadOnlyList<PinEntry>? pins, IReadOnlyList<FavouriteWorkoutRef>? workouts = null)
    {
        var result = new List<FavouriteGroup>();
        if (pins is null || pins.Count == 0) return result;

        var complexes = bundle?.Complexes ?? new List<Complex>();
        var redirects = bundle?.ComplexRedirects;
        var conditioning = bundle?.Conditioning ?? new List<ConditioningProtocol>();
        var programs = bundle?.Programs ?? new List<Program>();
        var dayWorkouts = bundle?.DayWorkouts ?? new List<DayWorkout>();
        var careCards = bundle?.Care?.Cards ?? new List<CareCard>();
        var workoutList = workouts ?? new List<FavouriteWorkoutRef>();

        Add(result, PinType.Complex, "Complexes", pins, p => ResolveComplex(p, complexes, redirects));
        Add(result, PinType.Conditioning, "Conditioning", pins, p => ResolveConditioning(p, conditioning));
        Add(result, PinType.Program, "Programs", pins, p => ResolveProgram(p, programs));
        Add(result, PinType.DayWorkout, "Day workouts", pins, p => ResolveDayWorkout(p, dayWorkouts));
        Add(result, PinType.Workout, "Workouts", pins, p => ResolveWorkout(p, workoutList));
        Add(result, PinType.CareCard, "Care cards", pins, p => ResolveCareCard(p, careCards));

        return result;
    }

    private static void Add(List<FavouriteGroup> groups, string kind, string label, IReadOnlyList<PinEntry> pins, Func<PinEntry, FavouriteItem> resolve)
    {
        var items = pins.Where(p => string.Equals(p.Type, kind, StringComparison.Ordinal)).Select(resolve).ToList();
        if (items.Count > 0) groups.Add(new FavouriteGroup(kind, label, items));
    }

    private static FavouriteItem ResolveComplex(PinEntry pin, IReadOnlyList<Complex> complexes, IReadOnlyDictionary<string, int>? redirects)
    {
        if (int.TryParse(PinRules.IdKey(pin.Id), out var id))
        {
            var (complex, _) = ComplexResolver.Resolve(complexes, redirects, id);
            if (complex is not null)
                return new FavouriteItem(PinType.Complex, $"complex:{complex.Id}", complex.Name, $"{complex.Sport} - {complex.Role} - {complex.Category}", true, ComplexId: complex.Id);
        }
        return Unavailable(PinType.Complex, pin, "Complex");
    }

    private static FavouriteItem ResolveConditioning(PinEntry pin, IReadOnlyList<ConditioningProtocol> list)
    {
        if (int.TryParse(PinRules.IdKey(pin.Id), out var id))
        {
            var p = list.FirstOrDefault(x => x.Id == id);
            if (p is not null)
                return new FavouriteItem(PinType.Conditioning, $"conditioning:{id}", p.Name, $"{p.Sport} - {p.Modality}", true, ConditioningId: id);
        }
        return Unavailable(PinType.Conditioning, pin, "Conditioning");
    }

    private static FavouriteItem ResolveProgram(PinEntry pin, IReadOnlyList<Program> programs)
    {
        if (int.TryParse(PinRules.IdKey(pin.Id), out var id))
        {
            Program? found = programs.FirstOrDefault(p => p.Id == id);
            if (found is null)
            {
                var pinEntry = PinEntry.ForInt(PinType.Program, id, pin.Name ?? "");
                found = programs.FirstOrDefault(p => PinRules.IsProgramPinned(new[] { pinEntry }, p, programs));
            }
            if (found is not null)
                return new FavouriteItem(PinType.Program, $"program:{found.Id}", found.Name, $"{found.Sport} - {found.Role}", true, ProgramId: found.Id);
        }
        return Unavailable(PinType.Program, pin, "Program");
    }

    private static FavouriteItem ResolveDayWorkout(PinEntry pin, IReadOnlyList<DayWorkout> list)
    {
        if (int.TryParse(PinRules.IdKey(pin.Id), out var id))
        {
            var w = list.FirstOrDefault(x => x.Id == id);
            if (w is not null)
                return new FavouriteItem(PinType.DayWorkout, $"day_workout:{id}", w.Name, w.MuscleGroup, true, DayWorkoutId: id);
        }
        return Unavailable(PinType.DayWorkout, pin, "Day workout");
    }

    private static FavouriteItem ResolveWorkout(PinEntry pin, IReadOnlyList<FavouriteWorkoutRef> list)
    {
        var id = PinRules.IdKey(pin.Id);
        if (!string.IsNullOrWhiteSpace(id))
        {
            var w = list.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.Ordinal));
            if (w is not null)
                return new FavouriteItem(PinType.Workout, $"workout:{id}", w.Name, "Workout", true, WorkoutId: id);
        }
        return Unavailable(PinType.Workout, pin, "Workout");
    }

    private static FavouriteItem ResolveCareCard(PinEntry pin, IReadOnlyList<CareCard> cards)
    {
        var id = PinRules.IdKey(pin.Id);
        if (!string.IsNullOrWhiteSpace(id))
        {
            var c = cards.FirstOrDefault(x => string.Equals(x.CardId, id, StringComparison.Ordinal));
            if (c is not null)
                return new FavouriteItem(PinType.CareCard, $"care_card:{id}", c.Title, "Care card", true, CareCardId: id);
        }
        return Unavailable(PinType.CareCard, pin, "Care card");
    }

    private static FavouriteItem Unavailable(string kind, PinEntry pin, string label)
    {
        var name = string.IsNullOrWhiteSpace(pin.Name) ? label : pin.Name;
        var key = $"{kind}:{PinRules.IdKey(pin.Id)}";
        return new FavouriteItem(kind, key, name, "Unavailable - no longer in the current data", false,
            ComplexId: kind == PinType.Complex && int.TryParse(PinRules.IdKey(pin.Id), out var cid) ? cid : null,
            ConditioningId: kind == PinType.Conditioning && int.TryParse(PinRules.IdKey(pin.Id), out var coid) ? coid : null,
            ProgramId: kind == PinType.Program && int.TryParse(PinRules.IdKey(pin.Id), out var pid) ? pid : null,
            DayWorkoutId: kind == PinType.DayWorkout && int.TryParse(PinRules.IdKey(pin.Id), out var did) ? did : null,
            WorkoutId: kind == PinType.Workout ? PinRules.IdKey(pin.Id) : null,
            CareCardId: kind == PinType.CareCard ? PinRules.IdKey(pin.Id) : null);
    }
}
