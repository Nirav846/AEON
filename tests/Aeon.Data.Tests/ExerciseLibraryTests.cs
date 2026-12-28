using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ExerciseLibraryTests
{
    private static readonly List<LibraryExercise> Entries = new()
    {
        new() { Name = "Alpha", Movements = new() { "Jump", "Rotation" }, Level = "Beginner", Muscles = "glutes", Equipment = new() { "Box" } },
        new() { Name = "Beta", Movements = new() { "Rotation" }, Level = "Advanced", Muscles = "obliques", Equipment = new() { "Cable" } },
    };

    private static string Names(IReadOnlyList<LibraryExercise> found)
        => string.Join("|", found.Select(e => e.Name));

    [Fact]
    public void MainMovementComesFirst()
        => Assert.Equal("Beta|Alpha", Names(ExerciseLibrary.Filter(Entries, movement: "Rotation")));

    [Fact]
    public void FiltersCombine()
        => Assert.Equal("Alpha", Names(ExerciseLibrary.Filter(Entries, movement: "Rotation", level: "Beginner", equipment: "Box")));

    [Fact]
    public void SearchCoversMuscles()
        => Assert.Equal("Beta", Names(ExerciseLibrary.Filter(Entries, text: "OBLIQ")));
}
