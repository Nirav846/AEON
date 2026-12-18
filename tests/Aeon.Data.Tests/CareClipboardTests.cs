using System.Text.Json;
using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class CareClipboardTests
{
    [Fact]
    public void CareCard_FormatsWholeCardAsPlainTextInAuthoredOrder()
    {
        var root = FindRepoRoot();
        var bundle = JsonSerializer.Deserialize<Bundle>(
            File.ReadAllBytes(Path.Combine(root, "build", "app-bundle.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var knee = bundle.Care.Cards.Single(c => c.CardId == "care_knee_front_pain");

        var text = ClipboardTextFormatter.ForCareCard(knee, bundle);
        var expected = string.Join("\n",
            "Front Knee Pain (Squats / Jumping)",
            "Ache at the front of the knee with squats, stairs, lunges or jumping. Load gently, then rebuild.",
            "",
            "BACK OFF OR REFER",
            "- Knee locks or gives way",
            "- Large or fast swelling",
            "- Cannot take weight",
            "- Numbness",
            "- Fever, or a hot red joint",
            "- Calf pain or swelling",
            "Train to mild discomfort that settles by the next day. If it builds or lingers, back off and get it assessed.",
            "",
            "CHECKS",
            "- Single-leg squat to a chair: note the depth where it starts",
            "- 10 low step-downs: note the wobblier side",
            "- Knee-to-wall ankle distance: compare sides",
            "",
            "SWAPS",
            "- Deep squat aches: Box squat or leg press to 90 degrees",
            "- Lunges aggravate: Low step-ups",
            "- Jumping flares it up: Bike intervals",
            "- Running hurts: Incline walk",
            "",
            "MOBILITY",
            "1. Ankle rocks - 2 x 10 each side",
            "   Dynamic",
            "2. Half-kneeling hip flexor stretch - 2 x 30s each side",
            "   Static",
            "",
            "STABILITY",
            "1. Single-leg balance reach - 3 x 6 each side",
            "   Early, no equipment",
            "2. Band lateral walks - 3 x 12 steps each way",
            "   Early, gym",
            "3. Slow step-down - 3 x 8 each side",
            "   3 seconds down",
            "   Build, no equipment",
            "",
            "STRENGTH",
            "1. Spanish squat hold - 5 x 45s",
            "   Band behind the knees, shins upright",
            "   Early, gym",
            "2. Wall sit - 5 x 30-45s",
            "   Hips about knee height",
            "   Early, no equipment",
            "3. Leg press to 90 degrees - 3 x 8-10",
            "   3 seconds lowering",
            "   Build, gym",
            "4. Box squat to a chair - 3 x 8-10",
            "   3 seconds lowering, light touch",
            "   Build, no equipment",
            "5. Split Squat to Skater Stick - 3 x 6 each side",
            "   Do the split squat only, skip the bounds",
            "   Build, gym",
            "6. Copenhagen to Skater Stick - 3 x 15-20s each side",
            "   Plank only",
            "   Build, gym",
            "7. Squat to Jump Contrast",
            "   Once box squats feel easy",
            "   Full, gym");
        Assert.Equal(expected, text.Replace("\r\n", "\n"));
    }

    [Fact]
    public void CareCard_AsWrittenDoseIsOmittedAndTagsUseWords()
    {
        var card = new CareCard
        {
            Title = "Card", Summary = "Summary",
            Mobility = new List<CareItem>
            {
                new() { Name = "Ankle rocks", Dose = "as written", Tag = "dynamic" }
            },
            Stability = new List<CareItem>
            {
                new() { Name = "Balance reach", Dose = "3 x 6", Tag = "early", Equipment = "no_equip" }
            }
        };

        var text = ClipboardTextFormatter.ForCareCard(card, null);
        Assert.Contains("1. Ankle rocks", text);
        Assert.DoesNotContain("as written", text);
        Assert.Contains("   Dynamic", text);
        Assert.Contains("1. Balance reach - 3 x 6", text);
        Assert.Contains("   Early, no equipment", text);
        Assert.DoesNotContain("[early · no_equip]", text);
    }

    [Fact]
    public void CareCard_LinkedItemUsesCurrentComplexNameAndMissingLinkFallsBack()
    {
        var card = new CareCard
        {
            Title = "Card", Summary = "Summary",
            Strength = new List<CareItem>
            {
                new() { Name = "Old name", Dose = "3 x 5", ComplexId = 99 },
                new() { Name = "Other", Dose = "3 x 5", ComplexId = 404 }
            }
        };
        var bundle = new Bundle
        {
            Complexes = new List<Complex> { new() { Id = 100, Name = "Current name" } },
            ComplexRedirects = new Dictionary<string, int> { ["99"] = 100 }
        };

        var text = ClipboardTextFormatter.ForCareCard(card, bundle);
        Assert.Contains("1. Current name - 3 x 5", text);
        Assert.Contains("2. no longer available - 3 x 5", text);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(dir.FullName, "build")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root.");
    }
}
