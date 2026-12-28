using System.Text.Json.Serialization;

namespace Aeon.Data;

/// <summary>
/// One training "complex". Field names and nullability are taken from
/// schema/complex.schema.json - not guessed. Note that swap_equipment, also_suits,
/// also_suits_roles, pattern_id and supersedes are all optional and genuinely absent
/// on many records, so they are nullable rather than defaulted.
/// </summary>
public sealed record Complex
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("pattern_id")] public string? PatternId { get; init; }
    [JsonPropertyName("supersedes")] public int? Supersedes { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("sport")] public string Sport { get; init; } = "";
    [JsonPropertyName("role")] public string Role { get; init; } = "";
    [JsonPropertyName("category")] public string Category { get; init; } = "";
    [JsonPropertyName("goals")] public List<string>? Goals { get; init; }
    [JsonPropertyName("muscles")] public string? Muscles { get; init; }
    [JsonPropertyName("how_to_perform")] public string? HowToPerform { get; init; }
    [JsonPropertyName("guidance")] public string? Guidance { get; init; }
    [JsonPropertyName("focus")] public string Focus { get; init; } = "";
    [JsonPropertyName("execution")] public string Execution { get; init; } = "";
    [JsonPropertyName("swap")] public string Swap { get; init; } = "";
    [JsonPropertyName("equipment")] public List<string> Equipment { get; init; } = new();
    [JsonPropertyName("swap_equipment")] public List<string>? SwapEquipment { get; init; }
    [JsonPropertyName("also_suits")] public List<string>? AlsoSuits { get; init; }
    [JsonPropertyName("also_suits_roles")] public List<string>? AlsoSuitsRoles { get; init; }
    [JsonPropertyName("sources")] public List<string>? Sources { get; init; }
    [JsonPropertyName("status")] public string Status { get; init; } = "";

    [JsonPropertyName("manual")] public Manual? Manual { get; init; }
}

public sealed record Manual
{
    [JsonPropertyName("why")] public string? Why { get; init; }
    [JsonPropertyName("cue")] public string? Cue { get; init; }
}

/// <summary>Circuit. From schema/circuit.schema.json. Note "Racquet Sports" is a
/// valid sport here but NOT in the complex enum - the two schemas disagree on
/// purpose, so Sport stays a plain string.</summary>
public sealed record Circuit
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("sport")] public string Sport { get; init; } = "";
    [JsonPropertyName("role")] public string Role { get; init; } = "";
    [JsonPropertyName("format")] public string Format { get; init; } = "";
    [JsonPropertyName("stations")] public List<Station> Stations { get; init; } = new();
    [JsonPropertyName("energy_system")] public string EnergySystem { get; init; } = "";
    [JsonPropertyName("coach_speak")] public string? CoachSpeak { get; init; }
    [JsonPropertyName("status")] public string Status { get; init; } = "";
}

public sealed record Station
{
    [JsonPropertyName("execution")] public string Execution { get; init; } = "";
    [JsonPropertyName("ref_type")] public string? RefType { get; init; }
    [JsonPropertyName("ref_id")] public int? RefId { get; init; }
}

/// <summary>Conditioning protocol. From schema/conditioning.schema.json.</summary>
public sealed record ConditioningProtocol
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("sport")] public string Sport { get; init; } = "";
    [JsonPropertyName("modality")] public string Modality { get; init; } = "";
    [JsonPropertyName("work_to_rest")] public string WorkToRest { get; init; } = "";
    [JsonPropertyName("male_target")] public string? MaleTarget { get; init; }
    [JsonPropertyName("female_target")] public string? FemaleTarget { get; init; }
    [JsonPropertyName("how_to")] public string? HowTo { get; init; }
    [JsonPropertyName("also_suits")] public List<string>? AlsoSuits { get; init; }
    [JsonPropertyName("status")] public string Status { get; init; } = "";
}

/// <summary>
/// Program. From schema/program.schema.json. A hand-written template of one
/// repeating week: sessions hold entries that point at an approved complex or
/// conditioning protocol by id. Prescriptions (sets, reps, rest) live only in
/// ProgramEntry.Rx and Program.Progression; the referenced records stay free of them.
/// </summary>
public sealed record Program
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("supersedes")] public int? Supersedes { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("sport")] public string Sport { get; init; } = "";
    [JsonPropertyName("role")] public string Role { get; init; } = "";
    [JsonPropertyName("goals")] public List<string> Goals { get; init; } = new();
    [JsonPropertyName("summary")] public string Summary { get; init; } = "";
    [JsonPropertyName("progression")] public string? Progression { get; init; }
    [JsonPropertyName("weeks")] public List<ProgramWeek>? Weeks { get; init; }
    [JsonPropertyName("waves")] public List<ProgramWave>? Waves { get; init; }
    [JsonPropertyName("week_rules")] public List<string>? WeekRules { get; init; }
    [JsonPropertyName("sessions")] public List<ProgramSession> Sessions { get; init; } = new();
    [JsonPropertyName("status")] public string Status { get; init; } = "";
}

public sealed record ProgramWeek
{
    [JsonPropertyName("week")] public int Week { get; init; }
    [JsonPropertyName("label")] public string Label { get; init; } = "";
}

public sealed record ProgramWave
{
    [JsonPropertyName("key")] public string Key { get; init; } = "";
    [JsonPropertyName("weeks")] public List<string> Weeks { get; init; } = new();
}

public sealed record ProgramSession
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("focus")] public string Focus { get; init; } = "";
    [JsonPropertyName("duration_min")] public int? DurationMin { get; init; }
    [JsonPropertyName("entries")] public List<ProgramEntry> Entries { get; init; } = new();
}

/// <summary>One line of a session. "ref" is a C# keyword-safe property name, so the
/// JSON name and the property name differ by necessity.</summary>
public sealed record ProgramEntry
{
    [JsonPropertyName("ref")] public string Kind { get; init; } = "";
    [JsonPropertyName("id")] public int? Id { get; init; }
    [JsonPropertyName("name")] public string? Name { get; init; }
    [JsonPropertyName("rx")] public string Rx { get; init; } = "";
    [JsonPropertyName("section")] public string? Section { get; init; }
    [JsonPropertyName("wave")] public string? Wave { get; init; }
    [JsonPropertyName("rest")] public string? Rest { get; init; }
    [JsonPropertyName("note")] public string? Note { get; init; }
}

/// <summary>
/// Concept. There is no schema/concept.schema.json in the repo - the authoritative
/// shape was read from data/concepts.jsonl itself. These records are a different
/// record type with no promote/reject lifecycle, which is why they carry neither
/// a `status` nor a `sport` field.
/// </summary>
public sealed record Concept
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("category")] public string Category { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("what")] public string What { get; init; } = "";
    [JsonPropertyName("why")] public string Why { get; init; } = "";
    [JsonPropertyName("cue")] public string Cue { get; init; } = "";
}

/// <summary>Single-day workout template. From schema/day_workout.schema.json.</summary>
public sealed record DayWorkout
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("muscle_group")] public string MuscleGroup { get; init; } = "";
    [JsonPropertyName("sports")] public List<string> Sports { get; init; } = new();
    [JsonPropertyName("blocks")] public List<DayWorkoutBlock> Blocks { get; init; } = new();
    [JsonPropertyName("status")] public string Status { get; init; } = "";
}

public sealed record DayWorkoutBlock
{
    [JsonPropertyName("type")] public string Type { get; init; } = "";
    [JsonPropertyName("exercises")] public List<DayWorkoutExercise> Exercises { get; init; } = new();
}

public sealed record DayWorkoutExercise
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("rx")] public string Rx { get; init; } = "";
    [JsonPropertyName("rest")] public string? Rest { get; init; }
    [JsonPropertyName("note")] public string? Note { get; init; }
    [JsonPropertyName("sport_notes")] public Dictionary<string, string>? SportNotes { get; init; }
}

/// <summary>One Care body area. Areas are shown in display_order; the app never
/// reorders the cards or the arrays within them.</summary>
public sealed record CareBodyArea
{
    [JsonPropertyName("area_id")] public string AreaId { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("display_order")] public int DisplayOrder { get; init; }
}

/// <summary>One exercise row inside a Care card. Optional fields are nullable
/// because the care_card schema makes cue, equipment, tag and complex_id optional.</summary>
public sealed record CareItem
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("dose")] public string Dose { get; init; } = "";
    [JsonPropertyName("cue")] public string? Cue { get; init; }
    [JsonPropertyName("equipment")] public string? Equipment { get; init; }
    [JsonPropertyName("tag")] public string? Tag { get; init; }
    [JsonPropertyName("complex_id")] public int? ComplexId { get; init; }
}

/// <summary>A "when X, do Y" fallback on a Care card.</summary>
public sealed record CareSwap
{
    [JsonPropertyName("when")] public string When { get; init; } = "";
    [JsonPropertyName("swap_to")] public string SwapTo { get; init; } = "";
}

/// <summary>A gym-floor lookup card. Arrays are authored coaching order and are
/// never sorted; tags early/build/full describe list order only.</summary>
public sealed record CareCard
{
    [JsonPropertyName("card_id")] public string CardId { get; init; } = "";
    [JsonPropertyName("area_id")] public string AreaId { get; init; } = "";
    [JsonPropertyName("display_order")] public int DisplayOrder { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("summary")] public string Summary { get; init; } = "";
    [JsonPropertyName("keywords")] public List<string> Keywords { get; init; } = new();
    [JsonPropertyName("back_off")] public CareBackOff? BackOff { get; init; }
    [JsonPropertyName("checks")] public List<string> Checks { get; init; } = new();
    [JsonPropertyName("swaps")] public List<CareSwap> Swaps { get; init; } = new();
    [JsonPropertyName("mobility")] public List<CareItem> Mobility { get; init; } = new();
    [JsonPropertyName("stability")] public List<CareItem> Stability { get; init; } = new();
    [JsonPropertyName("strength")] public List<CareItem> Strength { get; init; } = new();
    [JsonPropertyName("pain_guide")] public CarePainGuide? PainGuide { get; init; }
    [JsonPropertyName("check_nearby")] public List<CareNearbyCheck> CheckNearby { get; init; } = new();
    [JsonPropertyName("warm_up")] public List<string> WarmUp { get; init; } = new();
    [JsonPropertyName("stage_tests")] public CareStageTests? StageTests { get; init; }
}

public sealed record CarePainGuide
{
    [JsonPropertyName("green")] public string Green { get; init; } = "";
    [JsonPropertyName("amber")] public string Amber { get; init; } = "";
    [JsonPropertyName("red")] public string Red { get; init; } = "";
}

public sealed record CareNearbyCheck
{
    [JsonPropertyName("area")] public string Area { get; init; } = "";
    [JsonPropertyName("test")] public string Test { get; init; } = "";
}

public sealed record CareStageTests
{
    [JsonPropertyName("build")] public string Build { get; init; } = "";
    [JsonPropertyName("full")] public string Full { get; init; } = "";
}

public sealed record CareBackOff
{
    [JsonPropertyName("refer_if")] public List<string> ReferIf { get; init; } = new();
    [JsonPropertyName("note")] public string Note { get; init; } = "";
}

/// <summary>The top-level "care" object in the V4 bundle.</summary>
public sealed record CareBundle
{
    [JsonPropertyName("body_areas")] public List<CareBodyArea> BodyAreas { get; init; } = new();
    [JsonPropertyName("cards")] public List<CareCard> Cards { get; init; } = new();
    [JsonPropertyName("glossary")] public List<GlossaryEntry> Glossary { get; init; } = new();
    [JsonPropertyName("library")] public List<LibraryExercise> Library { get; init; } = new();
}

/// <summary>A short how-to for an exercise or training term.</summary>
public sealed record GlossaryEntry
{
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("aliases")] public List<string> Aliases { get; init; } = new();
    [JsonPropertyName("cue")] public string Cue { get; init; } = "";
}

/// <summary>The data arrays plus the build metadata, as written to
/// build/app-bundle.json by scripts/build_bundle.py.</summary>
public sealed record Bundle
{
    [JsonPropertyName("complexes")] public List<Complex> Complexes { get; init; } = new();
    [JsonPropertyName("circuits")] public List<Circuit> Circuits { get; init; } = new();
    [JsonPropertyName("conditioning")] public List<ConditioningProtocol> Conditioning { get; init; } = new();
    [JsonPropertyName("concepts")] public List<Concept> Concepts { get; init; } = new();
    // A bundle written before programs existed simply omits the key, and JsonSerializer
    // then leaves this default-empty list alone - so callers never see null.
    [JsonPropertyName("programs")] public List<Program> Programs { get; init; } = new();
    // Single-day templates. Absent on older bundles => default empty list.
    [JsonPropertyName("day_workouts")] public List<DayWorkout> DayWorkouts { get; init; } = new();
    // Absent on pre-V4 bundles; default empty so callers never see null.
    [JsonPropertyName("care")] public CareBundle Care { get; init; } = new();
    [JsonPropertyName("complex_redirects")] public Dictionary<string, int>? ComplexRedirects { get; init; }
    [JsonPropertyName("version")] public string Version { get; init; } = "";
    [JsonPropertyName("generated_at")] public DateTimeOffset GeneratedAt { get; init; }

    [JsonIgnore]
    public int TotalRecords =>
        Complexes.Count + Circuits.Count + Conditioning.Count + Concepts.Count + Care.Cards.Count;
}

/// <summary>build/bundle-meta.json - the tiny manifest the app polls first.</summary>
public sealed record BundleMeta
{
    [JsonPropertyName("version")] public string Version { get; init; } = "";
    [JsonPropertyName("generated_at")] public DateTimeOffset GeneratedAt { get; init; }
    [JsonPropertyName("record_counts")] public Dictionary<string, int> RecordCounts { get; init; } = new();
}