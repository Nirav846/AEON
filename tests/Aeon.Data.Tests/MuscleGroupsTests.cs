using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class MuscleGroupsTests
{
    private static string Groups(string muscles) => string.Join("|", MuscleGroups.For(muscles));

    [Fact]
    public void MixedComplexShowsUnderEachPrimaryGroup()
        => Assert.Equal("Chest|Shoulders|Triceps", Groups("pectoralis major, anterior deltoid, triceps, obliques"));

    [Fact]
    public void LaterStabilisersAreIgnored()
        => Assert.Equal("Quads|Glutes", Groups("quadriceps, gluteus maximus, gluteus medius, obliques"));

    [Fact]
    public void BicepsFemorisIsAHamstring()
        => Assert.Equal("Hamstrings", Groups("biceps femoris"));
}
