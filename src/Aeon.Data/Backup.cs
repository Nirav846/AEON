using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Aeon.Data;

public sealed class BackupDocument
{
    [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = BackupCodec.CurrentSchemaVersion;
    [JsonPropertyName("created_utc")] public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    [JsonPropertyName("workouts")] public List<BackupWorkout> Workouts { get; set; } = new();
    [JsonPropertyName("pins")] public List<PinEntry> Pins { get; set; } = new();
    [JsonPropertyName("checksum")] public string Checksum { get; set; } = "";
}

public sealed class BackupWorkout
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("meta")] public string Meta { get; set; } = "";
    [JsonPropertyName("created_utc")] public DateTimeOffset CreatedUtc { get; set; }
    [JsonPropertyName("updated_utc")] public DateTimeOffset UpdatedUtc { get; set; }
    [JsonPropertyName("entries")] public List<BackupWorkoutEntry> Entries { get; set; } = new();
}

public sealed class BackupWorkoutEntry
{
    [JsonPropertyName("ref_type")] public string RefType { get; set; } = "";
    [JsonPropertyName("ref_id")] public int RefId { get; set; }
    [JsonPropertyName("name_snapshot")] public string NameSnapshot { get; set; } = "";
    [JsonPropertyName("prescription")] public string Prescription { get; set; } = "";
}

public sealed record BackupReadResult(bool Ok, BackupDocument? Document, string? Error)
{
    public static BackupReadResult Fail(string error) => new(false, null, error);
    public static BackupReadResult Success(BackupDocument doc) => new(true, doc, null);
}

public static class BackupCodec
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string BuildJson(IEnumerable<BackupWorkout> workouts, IEnumerable<PinEntry> pins, DateTimeOffset createdUtc)
    {
        var doc = new BackupDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            CreatedUtc = createdUtc,
            Workouts = workouts?.Select(CloneWorkout).ToList() ?? new List<BackupWorkout>(),
            Pins = pins?.Select(ClonePin).ToList() ?? new List<PinEntry>(),
            Checksum = ""
        };
        doc.Checksum = ComputeChecksum(doc);
        return JsonSerializer.Serialize(doc, Json);
    }

    public static byte[] BuildUtf8(IEnumerable<BackupWorkout> workouts, IEnumerable<PinEntry> pins, DateTimeOffset createdUtc)
        => Encoding.UTF8.GetBytes(BuildJson(workouts, pins, createdUtc));

    public static bool IsEmpty(IEnumerable<BackupWorkout>? workouts, IEnumerable<PinEntry>? pins)
        => !(workouts?.Any() ?? false) && !(pins?.Any() ?? false);

    public static BackupReadResult ParseAndValidate(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return BackupReadResult.Fail("Backup file is empty.");

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return BackupReadResult.Fail("Backup file is not valid JSON.");
        }

        if (node is not JsonObject obj)
            return BackupReadResult.Fail("Backup file format is invalid.");

        if (!obj.TryGetPropertyValue("schema_version", out var svNode) || svNode is not JsonValue svVal || !svVal.TryGetValue<int>(out var schemaVersion))
            return BackupReadResult.Fail("Backup file is missing schema_version.");

        if (schemaVersion > CurrentSchemaVersion)
            return BackupReadResult.Fail($"Backup file was created by a newer version of AEON (schema {schemaVersion}). This app cannot restore it.");

        if (schemaVersion < 1)
            return BackupReadResult.Fail("Backup file schema_version is invalid.");

        if (!obj.TryGetPropertyValue("checksum", out var csNode) || csNode is not JsonValue csVal || !csVal.TryGetValue<string>(out var checksum) || string.IsNullOrWhiteSpace(checksum))
            return BackupReadResult.Fail("Backup file is missing checksum.");

        BackupDocument? doc;
        try
        {
            doc = obj.Deserialize<BackupDocument>(Json);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return BackupReadResult.Fail("Backup file could not be read.");
        }

        if (doc is null)
            return BackupReadResult.Fail("Backup file could not be read.");

        if (doc.Workouts is null || doc.Pins is null)
            return BackupReadResult.Fail("Backup file is missing workouts or pins.");

        var expected = ComputeChecksum(doc);
        if (!string.Equals(expected, doc.Checksum?.Trim(), StringComparison.OrdinalIgnoreCase))
            return BackupReadResult.Fail("Backup file checksum does not match. The file may be corrupt.");

        var validationError = ValidateContents(doc);
        if (validationError is not null)
            return BackupReadResult.Fail(validationError);

        // normalize nulls
        foreach (var w in doc.Workouts)
        {
            w.Entries ??= new List<BackupWorkoutEntry>();
            w.Name ??= "";
            w.Meta ??= "";
            w.Id ??= "";
            foreach (var e in w.Entries)
            {
                e.RefType ??= "";
                e.NameSnapshot ??= "";
                e.Prescription ??= "";
            }
        }
        foreach (var p in doc.Pins)
        {
            p.Type ??= "";
            p.Name ??= "";
        }

        return BackupReadResult.Success(doc);
    }

    public static string? ValidateContents(BackupDocument doc)
    {
        var seenWorkoutIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var w in doc.Workouts)
        {
            if (w is null) return "Backup file contains an invalid workout.";
            if (string.IsNullOrWhiteSpace(w.Id)) return "Backup file contains a workout with missing id.";
            if (!seenWorkoutIds.Add(w.Id)) return "Backup file contains duplicate workout ids.";
            if (w.Name is null) return "Backup file contains an invalid workout name.";
            if (w.Entries is null) return "Backup file contains a workout with missing entries.";
            for (var i = 0; i < w.Entries.Count; i++)
            {
                var e = w.Entries[i];
                if (e is null) return "Backup file contains an invalid workout entry.";
                if (e.RefType != "complex" && e.RefType != "conditioning" && e.RefType != "exercise")
                    return "Backup file contains an invalid workout entry type.";
                if (e.RefType == "exercise")
                {
                    if (e.RefId != 0) return "Backup file contains an invalid exercise entry id.";
                }
                else
                {
                    if (e.RefId <= 0) return "Backup file contains an invalid workout entry id.";
                }
            }
        }

        foreach (var p in doc.Pins)
        {
            if (p is null) return "Backup file contains an invalid pin.";
            if (string.IsNullOrWhiteSpace(p.Type)) return "Backup file contains a pin with missing type.";
            if (p.Type != PinType.Complex && p.Type != PinType.Conditioning && p.Type != PinType.DayWorkout && p.Type != PinType.Program && p.Type != PinType.Workout && p.Type != PinType.CareCard)
                return "Backup file contains an invalid pin type.";
            var key = PinRules.IdKey(p.Id);
            if (string.IsNullOrWhiteSpace(key)) return "Backup file contains a pin with missing id.";
            if (p.Type == PinType.Workout || p.Type == PinType.CareCard)
            {
                // string id expected, but allow any non-empty key
            }
            else
            {
                if (!int.TryParse(key, out var n) || n <= 0) return "Backup file contains a pin with invalid numeric id.";
            }
        }

        return null;
    }

    public static string ComputeChecksum(BackupDocument doc)
    {
        // Canonical payload: same fields except checksum.
        var payload = new JsonObject
        {
            ["schema_version"] = doc.SchemaVersion,
            ["created_utc"] = doc.CreatedUtc.ToString("O"),
            ["workouts"] = JsonSerializer.SerializeToNode(doc.Workouts ?? new List<BackupWorkout>(), Json)!,
            ["pins"] = JsonSerializer.SerializeToNode(doc.Pins ?? new List<PinEntry>(), Json)!,
        };
        var bytes = Encoding.UTF8.GetBytes(payload.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static BackupWorkout CloneWorkout(BackupWorkout w) => new()
    {
        Id = w.Id ?? "",
        Name = w.Name ?? "",
        Meta = w.Meta ?? "",
        CreatedUtc = w.CreatedUtc,
        UpdatedUtc = w.UpdatedUtc,
        Entries = (w.Entries ?? new List<BackupWorkoutEntry>()).Select(e => new BackupWorkoutEntry
        {
            RefType = e.RefType ?? "",
            RefId = e.RefId,
            NameSnapshot = e.NameSnapshot ?? "",
            Prescription = e.Prescription ?? "",
        }).ToList()
    };

    private static PinEntry ClonePin(PinEntry p) => new()
    {
        Type = p.Type ?? "",
        Id = p.Id.Clone(),
        Name = p.Name ?? ""
    };
}
