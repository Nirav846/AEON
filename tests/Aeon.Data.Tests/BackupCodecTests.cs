using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BackupCodecTests
{
    [Fact]
    public void ExerciseEntry_RoundTrips_AndValidates()
    {
        var workouts = new List<BackupWorkout>
        {
            new() {
                Id="w2", Name="Day B", Meta="", CreatedUtc=DateTimeOffset.Parse("2026-01-01T00:00:00Z"), UpdatedUtc=DateTimeOffset.Parse("2026-01-02T00:00:00Z"),
                Entries = new List<BackupWorkoutEntry>{ new(){ RefType="exercise", RefId=0, NameSnapshot="Trap Bar Deadlift", Prescription="3 x 3 @ RPE 6" } }
            }
        };
        var json = BackupCodec.BuildJson(workouts, new List<PinEntry>(), DateTimeOffset.Parse("2026-12-16T00:00:00Z"));
        var result = BackupCodec.ParseAndValidate(json);
        Assert.True(result.Ok);
        Assert.NotNull(result.Document);
        var e = Assert.Single(result.Document!.Workouts[0].Entries);
        Assert.Equal("exercise", e.RefType);
        Assert.Equal(0, e.RefId);
        Assert.Equal("Trap Bar Deadlift", e.NameSnapshot);
    }

    [Fact]
    public void RoundTrip_Works()
    {
        var workouts = new List<BackupWorkout>
        {
            new() {
                Id="w1", Name="Day A", Meta="note", CreatedUtc=DateTimeOffset.Parse("2026-01-01T00:00:00Z"), UpdatedUtc=DateTimeOffset.Parse("2026-01-02T00:00:00Z"),
                Entries = new List<BackupWorkoutEntry>{ new(){ RefType="complex", RefId=10, NameSnapshot="Squat", Prescription="3x5" } }
            }
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Complex, 10, "Squat"), PinEntry.ForString(PinType.Workout, "w1", "Day A") };

        var json = BackupCodec.BuildJson(workouts, pins, DateTimeOffset.Parse("2026-12-16T00:00:00Z"));
        var result = BackupCodec.ParseAndValidate(json);

        Assert.True(result.Ok);
        Assert.NotNull(result.Document);
        Assert.Equal(1, result.Document!.SchemaVersion);
        Assert.Single(result.Document.Workouts);
        Assert.Equal("Day A", result.Document.Workouts[0].Name);
        Assert.Equal("3x5", result.Document.Workouts[0].Entries[0].Prescription);
        Assert.Equal(2, result.Document.Pins.Count);
        Assert.Equal("10", PinRules.IdKey(result.Document.Pins[0].Id));
    }

    [Fact]
    public void CorruptJson_Rejected()
    {
        var result = BackupCodec.ParseAndValidate("{ nope");
        Assert.False(result.Ok);
        Assert.Contains("not valid JSON", result.Error);
    }

    [Fact]
    public void BadChecksum_Rejected()
    {
        var json = BackupCodec.BuildJson(new List<BackupWorkout>(), new List<PinEntry>{ PinEntry.ForInt(PinType.Complex,1,"A") }, DateTimeOffset.UtcNow);
        var tampered = json.Replace("\"schema_version\": 1", "\"schema_version\": 1"); // no-op
        // tamper payload
        tampered = json.Replace("\"name\": \"A\"", "\"name\": \"B\"");
        var result = BackupCodec.ParseAndValidate(tampered);
        Assert.False(result.Ok);
        Assert.Contains("checksum", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NewerVersion_RejectedWithClearMessage()
    {
        var json = BackupCodec.BuildJson(new List<BackupWorkout>(), new List<PinEntry>(), DateTimeOffset.UtcNow);
        using var doc = JsonDocument.Parse(json);
        var obj = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        obj["schema_version"] = 99;
        // recompute checksum for that tampered doc? no - even if checksum matched, version should be rejected first.
        var result = BackupCodec.ParseAndValidate(obj.ToJsonString());
        Assert.False(result.Ok);
        Assert.Contains("newer version", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EmptyState_Detected()
    {
        Assert.True(BackupCodec.IsEmpty(new List<BackupWorkout>(), new List<PinEntry>()));
        Assert.False(BackupCodec.IsEmpty(new List<BackupWorkout>{ new BackupWorkout{ Id="w1", Name="n" } }, new List<PinEntry>()));
        Assert.False(BackupCodec.IsEmpty(new List<BackupWorkout>(), new List<PinEntry>{ PinEntry.ForInt(PinType.Complex,1,"x") }));
    }

    [Fact]
    public void InvalidContents_Rejected()
    {
        var json = BackupCodec.BuildJson(new List<BackupWorkout>(), new List<PinEntry>{ new PinEntry{ Type="bad", Id = JsonSerializer.SerializeToElement(1), Name="x" } }, DateTimeOffset.UtcNow);
        var result = BackupCodec.ParseAndValidate(json);
        Assert.False(result.Ok);
        Assert.Contains("invalid pin type", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MissingChecksum_Rejected()
    {
        var obj = System.Text.Json.Nodes.JsonNode.Parse(BackupCodec.BuildJson(new List<BackupWorkout>(), new List<PinEntry>(), DateTimeOffset.UtcNow))!.AsObject();
        obj.Remove("checksum");
        var result = BackupCodec.ParseAndValidate(obj.ToJsonString());
        Assert.False(result.Ok);
        Assert.Contains("checksum", result.Error!, StringComparison.OrdinalIgnoreCase);
    }
}
