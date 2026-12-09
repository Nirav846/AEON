using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ConditioningModelTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void ConditioningProtocol_DeserializesHowTo_WhenPresent()
    {
        const string json = """
            {
              "id": 1,
              "name": "Test",
              "sport": "Cricket",
              "modality": "Treadmill",
              "work_to_rest": "1:1",
              "male_target": "10 km/h",
              "female_target": "8 km/h",
              "how_to": "Do the thing carefully.",
              "status": "approved"
            }
            """;

        var protocol = JsonSerializer.Deserialize<ConditioningProtocol>(json, JsonOptions);

        Assert.NotNull(protocol);
        Assert.Equal("Do the thing carefully.", protocol!.HowTo);
    }

    [Fact]
    public void ConditioningProtocol_DeserializesHowTo_AsNull_WhenAbsent()
    {
        const string json = """
            {
              "id": 1,
              "name": "Test",
              "sport": "Cricket",
              "modality": "Treadmill",
              "work_to_rest": "1:1",
              "status": "approved"
            }
            """;

        var protocol = JsonSerializer.Deserialize<ConditioningProtocol>(json, JsonOptions);

        Assert.NotNull(protocol);
        Assert.Null(protocol!.HowTo);
    }

    [Fact]
    public void RealBundle_ConditioningHowTo_WhenPresent_IsNonWhitespaceAndAtMost700Chars()
    {
        var bundle = LoadBundle();
        Assert.NotEmpty(bundle.Conditioning);

        foreach (var protocol in bundle.Conditioning)
        {
            if (protocol.HowTo is null) continue;
            Assert.False(string.IsNullOrWhiteSpace(protocol.HowTo), $"conditioning id {protocol.Id} has blank how_to");
            Assert.True(protocol.HowTo.Length <= 700, $"conditioning id {protocol.Id} how_to too long: {protocol.HowTo.Length}");
        }
    }

    private static Bundle LoadBundle()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "build", "app-bundle.json");
            if (File.Exists(candidate))
            {
                var json = File.ReadAllText(candidate);
                return JsonSerializer.Deserialize<Bundle>(json, JsonOptions)!;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not locate build/app-bundle.json by walking up from test base directory.");
    }
}