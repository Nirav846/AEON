using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class CareResolverTests
{
    private static Bundle SampleBundle() => new()
    {
        Care = new CareBundle
        {
            BodyAreas = new List<CareBodyArea>
            {
                new() { AreaId = "area_knee", Name = "Knee", DisplayOrder = 2 },
                new() { AreaId = "area_neck", Name = "Neck", DisplayOrder = 1 },
            },
            Cards = new List<CareCard>
            {
                new()
                {
                    CardId = "care_knee", AreaId = "area_knee", DisplayOrder = 1,
                    Title = "Front Knee Ache", Summary = "Ache with squats and stairs",
                    Keywords = new List<string> { "squat", "jumper's knee" },
                    Mobility = new List<CareItem>
                    {
                        new() { Name = "Ankle rocks", Dose = "2 x 10", Tag = "dynamic" },
                    },
                    Stability = new List<CareItem>
                    {
                        new() { Name = "Band walks", Dose = "3 x 12", Equipment = "gym", Tag = "early" },
                        new() { Name = "Balance reach", Dose = "3 x 6", Equipment = "no_equip", Tag = "early" },
                    },
                },
                new()
                {
                    CardId = "care_neck", AreaId = "area_neck", DisplayOrder = 1,
                    Title = "Neck Tightness", Summary = "Tightness after long desk sessions",
                    Keywords = new List<string> { "desk" },
                    Stability = new List<CareItem>()
                },
            }
        },
        Complexes = new List<Complex>(),
        ComplexRedirects = new Dictionary<string, int>()
    };

    [Fact]
    public void CardsForArea_ReturnsOnlyThatAreaInAuthoredOrder()
    {
        var cards = CareResolver.CardsForArea(SampleBundle(), "area_knee");
        Assert.Single(cards);
        Assert.Equal("care_knee", cards[0].CardId);
        Assert.Empty(CareResolver.CardsForArea(SampleBundle(), "area_neck").First().Stability);
    }

    [Theory]
    [InlineData("KNEE")]
    [InlineData("squats")]
    [InlineData("jumper")]
    [InlineData("desk")]
    [InlineData("")]
    public void Search_MatchesTitleSummaryKeywordsAndAreaNameCaseInsensitively(string query)
    {
        var hits = CareResolver.Search(SampleBundle(), query);
        Assert.NotEmpty(hits);
    }

    [Fact]
    public void NoEquipFilter_KeepsOrderAndAlwaysShowsMobility()
    {
        var knee = CareResolver.CardsForArea(SampleBundle(), "area_knee")[0];
        var stability = CareResolver.FilterItems(knee.Stability, noEquipOnly: true);
        Assert.Single(stability);
        Assert.Equal("Balance reach", stability[0].Name);

        var mobility = CareResolver.FilterItems(knee.Mobility, noEquipOnly: true, isMobility: true);
        Assert.Single(mobility);
        Assert.Equal("Ankle rocks", mobility[0].Name);
    }

    [Fact]
    public void NoEquipFilter_MobilityAlwaysShowsEvenWhenUntagged()
    {
        var mobility = new List<CareItem>
        {
            new() { Name = "Breathing drill", Dose = "5 breaths", Equipment = "gym" }
        };
        Assert.Single(CareResolver.FilterItems(mobility, noEquipOnly: true, isMobility: true));
        Assert.Empty(CareResolver.FilterItems(mobility, noEquipOnly: true));
    }

    [Fact]
    public void LookupComplex_FallsBackGracefullyForUnavailableLinks()
    {
        var bundle = SampleBundle();
        var missing = CareResolver.LookupComplex(bundle, 999);
        Assert.False(missing.Found);
        Assert.Equal("no longer available", missing.Name);

        // Redirected superseded id resolves through the V4 redirect table.
        bundle = bundle with
        {
            Complexes = new List<Complex>
            {
                new() { Id = 100, Name = "Current Complex", Status = "approved" }
            },
            ComplexRedirects = new Dictionary<string, int> { ["99"] = 100 }
        };
        var redirected = CareResolver.LookupComplex(bundle, 99);
        Assert.True(redirected.Found);
        Assert.Equal("Current Complex", redirected.Name);
    }
}
