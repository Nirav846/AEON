using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aeon.Data;

public static class PinType
{
    public const string Complex = "complex";
    public const string Conditioning = "conditioning";
    public const string DayWorkout = "day_workout";
    public const string Program = "program";
    public const string Workout = "workout";
    public const string CareCard = "care_card";
}

public sealed class PinDocument
{
    [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("pins")] public List<PinEntry> Pins { get; set; } = new();
}

public sealed class PinEntry
{
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    // int for bundle items, string for user workouts.
    [JsonPropertyName("id")] public JsonElement Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";

    public string IdKey() => PinRules.IdKey(Id);

    public static PinEntry ForInt(string type, int id, string name)
        => new() { Type = type, Id = JsonSerializer.SerializeToElement(id), Name = name ?? "" };

    public static PinEntry ForString(string type, string id, string name)
        => new() { Type = type, Id = JsonSerializer.SerializeToElement(id ?? ""), Name = name ?? "" };
}

public static class PinRules
{
    public static string IdKey(JsonElement id)
        => id.ValueKind switch
        {
            JsonValueKind.String => id.GetString() ?? "",
            JsonValueKind.Number => id.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Undefined => "",
            JsonValueKind.Null => "",
            _ => id.GetRawText()
        };

    public static bool SameId(JsonElement a, JsonElement b) => string.Equals(IdKey(a), IdKey(b), StringComparison.Ordinal);

    public static string IntKey(int id) => id.ToString();

    public static bool IsComplexPinned(IReadOnlyList<PinEntry>? pins, int complexId, IReadOnlyDictionary<string, int>? redirects = null)
    {
        if (pins is null) return false;
        var target = complexId.ToString();
        foreach (var p in pins)
        {
            if (!string.Equals(p.Type, PinType.Complex, StringComparison.Ordinal)) continue;
            var key = IdKey(p.Id);
            if (string.Equals(key, target, StringComparison.Ordinal)) return true;
            if (redirects is not null && redirects.TryGetValue(key, out var to) && to == complexId) return true;
        }
        return false;
    }

    public static bool IsConditioningPinned(IReadOnlyList<PinEntry>? pins, int id) => HasIntPin(pins, PinType.Conditioning, id);
    public static bool IsDayWorkoutPinned(IReadOnlyList<PinEntry>? pins, int id) => HasIntPin(pins, PinType.DayWorkout, id);

    public static bool IsWorkoutPinned(IReadOnlyList<PinEntry>? pins, string? id)
    {
        if (pins is null || string.IsNullOrEmpty(id)) return false;
        return pins.Any(p => string.Equals(p.Type, PinType.Workout, StringComparison.Ordinal)
            && string.Equals(IdKey(p.Id), id, StringComparison.Ordinal));
    }

    public static bool IsCareCardPinned(IReadOnlyList<PinEntry>? pins, string? cardId)
    {
        if (pins is null || string.IsNullOrWhiteSpace(cardId)) return false;
        return pins.Any(p => string.Equals(p.Type, PinType.CareCard, StringComparison.Ordinal)
            && string.Equals(IdKey(p.Id), cardId, StringComparison.Ordinal));
    }

    public static bool IsProgramPinned(IReadOnlyList<PinEntry>? pins, Program? program, IReadOnlyList<Program>? allPrograms = null)
    {
        if (pins is null || program is null) return false;
        foreach (var p in pins)
        {
            if (!string.Equals(p.Type, PinType.Program, StringComparison.Ordinal)) continue;
            var key = IdKey(p.Id);
            if (string.Equals(key, program.Id.ToString(), StringComparison.Ordinal)) return true;
            // pin stored for an older id that this current program supersedes (direct or chain)
            if (IsSupersededBy(program, key, allPrograms)) return true;
            // name snapshot fallback (programs replaced/renamed by id chain)
            if (!string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(program.Name)
                && string.Equals(p.Name.Trim(), program.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsSupersededBy(Program current, string pinnedIdKey, IReadOnlyList<Program>? allPrograms)
    {
        // walk back from current.Supersedes chain
        var seen = new HashSet<int>();
        var cursor = current.Supersedes;
        var byId = allPrograms?.Where(x => x != null).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
        while (cursor.HasValue && seen.Add(cursor.Value))
        {
            if (string.Equals(cursor.Value.ToString(), pinnedIdKey, StringComparison.Ordinal)) return true;
            if (byId is not null && byId.TryGetValue(cursor.Value, out var older))
                cursor = older.Supersedes;
            else
                break;
        }
        // also handle case where pinned points at an old id and current is in supersedes chain forward? not needed.
        return false;
    }

    private static bool HasIntPin(IReadOnlyList<PinEntry>? pins, string type, int id)
    {
        if (pins is null) return false;
        var key = id.ToString();
        return pins.Any(p => string.Equals(p.Type, type, StringComparison.Ordinal) && string.Equals(IdKey(p.Id), key, StringComparison.Ordinal));
    }

    public static IReadOnlyList<T> PinnedFirst<T>(IEnumerable<T>? items, Func<T, bool> isPinned)
    {
        if (items is null) return Array.Empty<T>();
        var pinned = new List<T>();
        var rest = new List<T>();
        foreach (var item in items)
        {
            if (isPinned(item)) pinned.Add(item); else rest.Add(item);
        }
        pinned.AddRange(rest);
        return pinned;
    }

    public static List<PinEntry> ToggleComplex(List<PinEntry> pins, int complexId, string name, IReadOnlyDictionary<string, int>? redirects = null)
        => ToggleInt(pins, PinType.Complex, complexId, name, redirects);

    public static List<PinEntry> ToggleConditioning(List<PinEntry> pins, int id, string name)
        => ToggleInt(pins, PinType.Conditioning, id, name, null);

    public static List<PinEntry> ToggleDayWorkout(List<PinEntry> pins, int id, string name)
        => ToggleInt(pins, PinType.DayWorkout, id, name, null);

    public static List<PinEntry> ToggleWorkout(List<PinEntry> pins, string id, string name)
    {
        var next = pins?.ToList() ?? new List<PinEntry>();
        var idx = next.FindIndex(p => string.Equals(p.Type, PinType.Workout, StringComparison.Ordinal) && string.Equals(IdKey(p.Id), id, StringComparison.Ordinal));
        if (idx >= 0) next.RemoveAt(idx);
        else next.Add(PinEntry.ForString(PinType.Workout, id, name));
        return next;
    }

    public static List<PinEntry> ToggleCareCard(List<PinEntry> pins, string cardId, string name)
    {
        var next = pins?.ToList() ?? new List<PinEntry>();
        var id = cardId ?? string.Empty;
        var idx = next.FindIndex(p => string.Equals(p.Type, PinType.CareCard, StringComparison.Ordinal)
            && string.Equals(IdKey(p.Id), id, StringComparison.Ordinal));
        if (idx >= 0) next.RemoveAt(idx);
        else next.Add(PinEntry.ForString(PinType.CareCard, id, name));
        return next;
    }

    public static List<PinEntry> ToggleProgram(List<PinEntry> pins, Program program, IReadOnlyList<Program>? allPrograms = null)
    {
        var next = pins?.ToList() ?? new List<PinEntry>();
        var before = next.Count;
        next.RemoveAll(p => IsProgramPinMatch(p, program, allPrograms));
        if (next.Count == before)
        {
            next.Add(PinEntry.ForInt(PinType.Program, program.Id, program.Name));
        }
        return next;
    }

    private static bool IsProgramPinMatch(PinEntry p, Program program, IReadOnlyList<Program>? allPrograms)
    {
        if (!string.Equals(p.Type, PinType.Program, StringComparison.Ordinal)) return false;
        var key = IdKey(p.Id);
        if (string.Equals(key, program.Id.ToString(), StringComparison.Ordinal)) return true;
        if (IsSupersededBy(program, key, allPrograms)) return true;
        // if pin points to a newer? check if pinned id is superseded by... reverse: program may be old pinned id and current supersedes it - handled above
        // also if pin is for a newer id that supersedes this program (unlikely) - check chain from pinned id down? no.
        // name fallback
        if (!string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(program.Name)
            && string.Equals(p.Name.Trim(), program.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;
        // also match when pinned id belongs to a program superseded by current? covered.
        // reverse: current is old, pinned is new id - detect by walking from pinned target
        if (int.TryParse(key, out var pinnedId) && allPrograms is not null)
        {
            var byId = allPrograms.Where(x => x != null).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
            if (byId.TryGetValue(pinnedId, out var pinnedProg) && IsSupersededBy(pinnedProg, program.Id.ToString(), allPrograms))
                return true;
        }
        return false;
    }

    private static List<PinEntry> ToggleInt(List<PinEntry>? pins, string type, int id, string name, IReadOnlyDictionary<string, int>? redirects)
    {
        var next = pins?.ToList() ?? new List<PinEntry>();
        var target = id.ToString();
        bool matches(PinEntry p)
        {
            if (!string.Equals(p.Type, type, StringComparison.Ordinal)) return false;
            var key = IdKey(p.Id);
            if (string.Equals(key, target, StringComparison.Ordinal)) return true;
            if (redirects is not null && redirects.TryGetValue(key, out var to) && to == id) return true;
            // also if this pin is for the new id and we're toggling from old id context? not expected
            return false;
        }
        var idx = next.FindIndex(p => matches(p));
        if (idx >= 0) next.RemoveAll(matches);
        else next.Add(PinEntry.ForInt(type, id, name));
        return next;
    }
}
