using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class FavouritesResolverTests
{
    [Fact]
    public void ResolvesPinsGrouped_AndMarksMissingUnavailable()
    {
        var bundle = new Bundle
        {
            Complexes = new List<Complex> { new() { Id = 1, Name = "Squat", Sport = "Cricket", Role = "All", Category = "Knee Dom", Focus = "f", Execution = "e", Swap = "s", Status = "approved" } },
            Conditioning = new List<ConditioningProtocol> { new() { Id = 2, Name = "Run", Sport = "Cricket", Modality = "Run", WorkToRest = "1:1", Status = "approved" } },
            DayWorkouts = new List<DayWorkout> { new() { Id = 3, Name = "Push", MuscleGroup = "Chest", Status = "approved" } },
            Programs = new List<Program> { new() { Id = 4, Name = "Prog", Sport = "Cricket", Role = "All", Status = "approved", Summary = "s" } },
            Care = new CareBundle { Cards = new List<CareCard> { new() { CardId = "knee-pain", AreaId = "knee", Title = "Knee Pain", Summary = "s" } } }
        };
        var pins = new List<PinEntry>
        {
            PinEntry.ForInt(PinType.Complex, 1, "Squat"),
            PinEntry.ForInt(PinType.Complex, 999, "Gone Complex"),
            PinEntry.ForInt(PinType.Conditioning, 2, "Run"),
            PinEntry.ForInt(PinType.DayWorkout, 3, "Push"),
            PinEntry.ForInt(PinType.Program, 4, "Prog"),
            PinEntry.ForString(PinType.Workout, "w1", "My Workout"),
            PinEntry.ForString(PinType.CareCard, "knee-pain", "Knee Pain"),
            PinEntry.ForString(PinType.CareCard, "missing", "Missing Card"),
        };
        var workouts = new List<FavouriteWorkoutRef> { new("w1", "My Workout") };

        var groups = FavouritesResolver.Resolve(bundle, pins, workouts);

        Assert.Equal(new[] { "Complexes", "Conditioning", "Programs", "Day workouts", "Workouts", "Care cards" }, groups.Select(g => g.Label).ToArray());
        var complexGroup = groups.First(g => g.Kind == PinType.Complex);
        Assert.Equal(2, complexGroup.Items.Count);
        Assert.True(complexGroup.Items[0].Available);
        Assert.False(complexGroup.Items[1].Available);
        Assert.Contains("Unavailable", complexGroup.Items[1].Subtitle);

        var care = groups.First(g => g.Kind == PinType.CareCard);
        Assert.True(care.Items[0].Available);
        Assert.False(care.Items[1].Available);
    }

    [Fact]
    public void ResolvesRedirectedComplexPin()
    {
        var bundle = new Bundle
        {
            Complexes = new List<Complex> { new() { Id = 20, Name = "New", Sport = "Cricket", Role = "All", Category = "Hip Dom", Focus = "f", Execution = "e", Swap = "s", Status = "approved" } },
            ComplexRedirects = new Dictionary<string, int> { ["10"] = 20 }
        };
        var pins = new List<PinEntry> { PinEntry.ForInt(PinType.Complex, 10, "Old") };
        var groups = FavouritesResolver.Resolve(bundle, pins);
        var item = Assert.Single(Assert.Single(groups).Items);
        Assert.True(item.Available);
        Assert.Equal(20, item.ComplexId);
        Assert.Equal("New", item.Name);
    }
}
