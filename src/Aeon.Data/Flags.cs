using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aeon.Data;

public static class FlagReason
{
    public const string TooHardToSetUp = "Too hard to set up";
    public const string CueUnclear = "Cue unclear";
    public const string NotSuitable = "Not suitable";
    public const string WrongEquipment = "Wrong equipment";
    public const string Other = "Other";

    public static readonly IReadOnlyList<string> All = new[]
    {
        TooHardToSetUp,
        CueUnclear,
        NotSuitable,
        WrongEquipment,
        Other,
    };
}

public sealed class FlagDocument
{
    [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("flags")] public List<FlagEntry> Flags { get; set; } = new();
}

public sealed class FlagEntry
{
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("id")] public JsonElement Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("reason")] public string Reason { get; set; } = "";
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("created_utc")] public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public string IdKey() => PinRules.IdKey(Id);

    public static FlagEntry ForInt(string type, int id, string name, string reason, string? note, DateTimeOffset createdUtc)
        => new() { Type = type, Id = JsonSerializer.SerializeToElement(id), Name = name ?? "", Reason = reason ?? "", Note = NormalizeNote(note), CreatedUtc = createdUtc };

    public static FlagEntry ForString(string type, string id, string name, string reason, string? note, DateTimeOffset createdUtc)
        => new() { Type = type, Id = JsonSerializer.SerializeToElement(id ?? ""), Name = name ?? "", Reason = reason ?? "", Note = NormalizeNote(note), CreatedUtc = createdUtc };

    public static string? NormalizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return null;
        var trimmed = note.Trim();
        return trimmed.Length <= 140 ? trimmed : trimmed.Substring(0, 140);
    }
}

public static class FlagTextFormatter
{
    public static string CopyAll(IReadOnlyList<FlagEntry>? flags)
    {
        if (flags is null || flags.Count == 0) return string.Empty;
        var blocks = flags.Select(f =>
            string.Join(Environment.NewLine, new[]
            {
                $"Type: {f.Type}",
                $"Id: {f.IdKey()}",
                $"Name: {f.Name}",
                $"Reason: {f.Reason}",
                $"Note: {f.Note ?? ""}",
                $"Date: {f.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")}"
            }));
        return string.Join(Environment.NewLine + Environment.NewLine, blocks);
    }
}
