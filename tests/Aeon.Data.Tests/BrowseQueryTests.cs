using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class BrowseQueryTests
{
    private static Complex C(int id, string sport, string role, string category, string name = "X",
        List<string>? alsoSuits = null, List<string>? alsoSuitsRoles = null)
        => new()
        {
            Id = id,
            Name = name,
            Sport = sport,
            Role = role,
            Category = category,
            AlsoSuits = alsoSuits,
            AlsoSuitsRoles = alsoSuitsRoles
        };

    [Fact]
    public void Sports_PrimaryOnly()
    {
        var rows = BrowseQuery.Sports([C(1, "Cricket", "Batsman", "Hip Dom"), C(2, "Cricket", "Pacer", "Push"), C(3, "Tennis", "All", "Pull")]);
        Assert.Equal(["Cricket", "Tennis"], rows.Select(r => r.Name).ToArray());
        var cricket = rows.Single(r => r.Name == "Cricket");
        Assert.Equal(2, cricket.PrimaryCount);
        Assert.Equal(0, cricket.AlsoCount);
        Assert.Equal("2 complexes", cricket.CountLabel);
    }

    [Fact]
    public void Sports_CrossSportAlsoSuits_IncludedInTargetSport()
    {
        var rows = BrowseQuery.Sports([
            C(1, "Tennis", "All", "Hip Dom", alsoSuits: ["Pickleball", "Badminton", "Cricket"]),
            C(2, "Cricket", "Batsman", "Pull")
        ]);
        var cricket = rows.Single(r => r.Name == "Cricket");
        Assert.Equal(1, cricket.PrimaryCount);
        Assert.Equal(1, cricket.AlsoCount);
        Assert.Equal("1 + 1 also", cricket.CountLabel);
        var tennis = rows.Single(r => r.Name == "Tennis");
        Assert.Equal(1, tennis.PrimaryCount);
        Assert.Equal(0, tennis.AlsoCount);
    }

    [Fact]
    public void Roles_AlsoSuitsRoles_SameSportOnly_AndCounts()
    {
        var rows = BrowseQuery.Roles([
            C(1, "Cricket", "Pacer", "Multi", alsoSuitsRoles: ["Batsman", "Spinner", "WK"]),
            C(2, "Cricket", "Batsman", "Hip Dom")
        ], "Cricket");

        Assert.Equal(["Batsman", "Pacer", "Spinner", "WK"], rows.Select(r => r.Role).ToArray());
        Assert.Equal((1, 1, "1 + 1 also"), (rows[0].PrimaryCount, rows[0].AlsoCount, rows[0].CountLabel)); // Batsman
        Assert.Equal((1, 0, "1 complexes"), (rows[1].PrimaryCount, rows[1].AlsoCount, rows[1].CountLabel)); // Pacer
        Assert.Equal((0, 1, "0 + 1 also"), (rows[2].PrimaryCount, rows[2].AlsoCount, rows[2].CountLabel)); // Spinner
    }

    [Fact]
    public void Roles_CrossSportAlsoSuits_AppearsOnlyUnderAll_AndSyntheticAll()
    {
        var rows = BrowseQuery.Roles([
            C(1, "Tennis", "All", "Hip Dom", alsoSuits: ["Cricket"]),
            C(2, "Cricket", "Batsman", "Pull")
        ], "Cricket");

        Assert.Contains(rows, r => r.Role == "All");
        var all = rows.Single(r => r.Role == "All");
        Assert.Equal(0, all.PrimaryCount);
        Assert.Equal(1, all.AlsoCount);
        Assert.DoesNotContain(rows.Where(r => r.Role != "All"), r => r.AlsoCount > 0 || r.PrimaryCount > 1);
        var batsman = rows.Single(r => r.Role == "Batsman");
        Assert.Equal(1, batsman.PrimaryCount);
        Assert.Equal(0, batsman.AlsoCount);
    }

    [Fact]
    public void Roles_NoCrossSportRowsInSpecificRole()
    {
        var rows = BrowseQuery.Roles([
            C(1, "Tennis", "All", "Hip Dom", alsoSuits: ["Cricket"]),
            C(2, "Cricket", "Batsman", "Pull")
        ], "Cricket");
        Assert.DoesNotContain(rows, r => r.Role == "Batsman" && r.AlsoCount != 0);
        Assert.DoesNotContain(rows, r => r.Role == "Pacer");
    }

    [Fact]
    public void Categories_IncludeAlsoSuitsRoles_AndCrossSportOnlyInAll()
    {
        var data = new[] {
            C(1, "Cricket", "Pacer", "Multi", alsoSuitsRoles: ["Batsman"]),
            C(2, "Cricket", "Batsman", "Hip Dom"),
            C(3, "Tennis", "All", "Pull", alsoSuits: ["Cricket"])
        };

        var batsmanCats = BrowseQuery.Categories(data, "Cricket", "Batsman");
        Assert.Contains(batsmanCats, r => r.Category == "Hip Dom" && r.PrimaryCount == 1 && r.AlsoCount == 0);
        Assert.Contains(batsmanCats, r => r.Category == "Multi" && r.PrimaryCount == 0 && r.AlsoCount == 1);
        Assert.DoesNotContain(batsmanCats, r => r.Category == "Pull"); // cross-sport not in specific role

        var allCats = BrowseQuery.Categories(data, "Cricket", "All");
        Assert.Contains(allCats, r => r.Category == "Pull" && r.PrimaryCount == 0 && r.AlsoCount == 1);
    }

    [Fact]
    public void Ideas_Badges_Dedupe_AndSort()
    {
        var data = new[] {
            C(10, "Cricket", "Batsman", "Hip Dom", "Zulu"),
            C(11, "Cricket", "Pacer", "Hip Dom", "Alpha", alsoSuitsRoles: ["Batsman"]),
            C(12, "Tennis", "All", "Hip Dom", "Mike", alsoSuits: ["Cricket"])
        };

        var batsman = BrowseQuery.Ideas(data, "Cricket", "Batsman", "Hip Dom");
        Assert.Equal(["Alpha", "Zulu"], batsman.Select(r => r.Complex.Name).ToArray()); // ordinal by name
        var alpha = batsman.Single(r => r.Complex.Id == 11);
        Assert.True(alpha.IsAlsoSuit);
        Assert.Equal("Also suits - from Pacer", alpha.AlsoSuitsNote);
        Assert.True(alpha.ShowAlsoSuits);
        var zulu = batsman.Single(r => r.Complex.Id == 10);
        Assert.False(zulu.IsAlsoSuit);

        var all = BrowseQuery.Ideas(data, "Cricket", "All", "Hip Dom");
        Assert.Single(all);
        Assert.Equal("Mike", all[0].Complex.Name);
        Assert.Equal("Also suits - from Tennis", all[0].AlsoSuitsNote);

        // dedupe by id
        var dup = BrowseQuery.Ideas([
            C(20, "Cricket", "Batsman", "Pull", "A", alsoSuitsRoles: ["Batsman"]) // nonsense but must not duplicate
        ], "Cricket", "Batsman", "Pull");
        Assert.Single(dup);
    }

    [Fact]
    public void NullAndEmpty_AlsoFields_AreSafe()
    {
        var data = new[] {
            C(1, "Cricket", "Batsman", "Pull", alsoSuits: null, alsoSuitsRoles: null),
            C(2, "Tennis", "All", "Pull", alsoSuits: new List<string>(), alsoSuitsRoles: new List<string>())
        };
        var sports = BrowseQuery.Sports(data);
        Assert.Equal(2, sports.Count);
        Assert.All(sports, s => Assert.Equal(0, s.AlsoCount));
        Assert.DoesNotContain(BrowseQuery.Roles(data, "Cricket"), r => r.Role != "Batsman");
    }

    [Fact]
    public void UniversalComplex_AppearsUnderEveryOtherSport_AllOnly_WithUniversalNote()
    {
        var data = new[]
        {
            C(1, "Universal", "All", "Hip Dom", "U", alsoSuits: ["Cricket"]), // dedupe when also lists a sport too
            C(2, "Cricket", "Batsman", "Pull", "C")
        };

        var sports = BrowseQuery.Sports(data).ToDictionary(r => r.Name);
        Assert.Equal((1, 0), (sports["Universal"].PrimaryCount, sports["Universal"].AlsoCount));
        Assert.Equal("1 complexes", sports["Universal"].CountLabel);
        Assert.Equal((1, 1), (sports["Cricket"].PrimaryCount, sports["Cricket"].AlsoCount));
        Assert.Equal("1 + 1 also", sports["Cricket"].CountLabel);

        var cricketRoles = BrowseQuery.Roles(data, "Cricket");
        Assert.Contains(cricketRoles, r => r.Role == "All" && r.PrimaryCount == 0 && r.AlsoCount == 1);
        Assert.DoesNotContain(cricketRoles, r => r.Role == "Batsman" && r.AlsoCount != 0);

        var allIdeas = BrowseQuery.Ideas(data, "Cricket", "All", "Hip Dom");
        var row = Assert.Single(allIdeas);
        Assert.Equal(1, row.Complex.Id);
        Assert.True(row.IsAlsoSuit);
        Assert.Equal("Universal", row.AlsoSuitsNote);

        // not in specific role
        var batsmanIdeas = BrowseQuery.Ideas(data, "Cricket", "Batsman", "Hip Dom");
        Assert.Empty(batsmanIdeas);
    }

    [Fact]
    public void UniversalComplex_CreatesSyntheticAllRole_ForSportWithNoPrimaryAll()
    {
        var data = new[]
        {
            C(1, "Universal", "All", "Pull", "U"),
            C(2, "Cricket", "Batsman", "Pull", "C")
        };

        var roles = BrowseQuery.Roles(data, "Cricket");
        Assert.Equal(["All", "Batsman"], roles.Select(r => r.Role).ToArray());
        var all = roles.Single(r => r.Role == "All");
        Assert.Equal(0, all.PrimaryCount);
        Assert.Equal(1, all.AlsoCount);
    }

    [Fact]
    public void Ordering_RolesAndCategories()
    {
        var roles = BrowseQuery.Roles([
            C(1, "Cricket", "Spinner", "Pull"),
            C(2, "Cricket", "All", "Pull"),
            C(3, "Cricket", "Batsman", "Pull")
        ], "Cricket");
        Assert.Equal(["All", "Batsman", "Spinner"], roles.Select(r => r.Role).ToArray());

        var cats = BrowseQuery.Categories([
            C(1, "Cricket", "All", "Pull"),
            C(2, "Cricket", "All", "Core"),
            C(3, "Cricket", "All", "Multi")
        ], "Cricket", "All");
        Assert.Equal(["Multi", "Core", "Pull"], cats.Select(c => c.Category).ToArray());
    }

    [Fact]
    public void Ideas_SpecificRole_ExcludesCrossSport()
    {
        var data = new[]
        {
            C(1, "Tennis", "All", "Hip Dom", "T", alsoSuits: ["Cricket"]),
            C(2, "Cricket", "Batsman", "Hip Dom", "B")
        };

        var batsman = BrowseQuery.Ideas(data, "Cricket", "Batsman", "Hip Dom");
        var batsmanRow = Assert.Single(batsman);
        Assert.Equal(2, batsmanRow.Complex.Id);
        Assert.False(batsmanRow.IsAlsoSuit);

        var all = BrowseQuery.Ideas(data, "Cricket", "All", "Hip Dom");
        var allRow = Assert.Single(all);
        Assert.Equal(1, allRow.Complex.Id);
        Assert.True(allRow.IsAlsoSuit);
        Assert.Equal("Also suits - from Tennis", allRow.AlsoSuitsNote);
    }

    [Fact]
    public void Roles_And_Categories_CountRecordOnce_WhenAlsoRolesContainsOwnRole()
    {
        var data = new[]
        {
            C(1, "Cricket", "Batsman", "Pull", "A", alsoSuitsRoles: ["Batsman"])
        };

        var roles = BrowseQuery.Roles(data, "Cricket");
        var batsman = Assert.Single(roles);
        Assert.Equal("Batsman", batsman.Role);
        Assert.Equal(1, batsman.PrimaryCount);
        Assert.Equal(0, batsman.AlsoCount);

        var categories = BrowseQuery.Categories(data, "Cricket", "Batsman");
        var pull = Assert.Single(categories);
        Assert.Equal("Pull", pull.Category);
        Assert.Equal(1, pull.PrimaryCount);
        Assert.Equal(0, pull.AlsoCount);
    }

    [Fact]
    public void Categories_And_Roles_DoNotDoubleCount_AcrossAlsoSources()
    {
        var data = new[]
        {
            C(1, "Cricket", "Pacer", "Multi", "A", alsoSuitsRoles: ["Batsman", "Spinner"]),
            C(2, "Tennis", "All", "Multi", "B", alsoSuits: ["Cricket"])
        };

        var batsmanCategories = BrowseQuery.Categories(data, "Cricket", "Batsman");
        var batsmanMulti = Assert.Single(batsmanCategories, r => r.Category == "Multi");
        Assert.Equal(0, batsmanMulti.PrimaryCount);
        Assert.Equal(1, batsmanMulti.AlsoCount);

        var allCategories = BrowseQuery.Categories(data, "Cricket", "All");
        var allMulti = Assert.Single(allCategories, r => r.Category == "Multi");
        Assert.Equal(0, allMulti.PrimaryCount);
        Assert.Equal(1, allMulti.AlsoCount);

        var roles = BrowseQuery.Roles(data, "Cricket");
        Assert.Equal((0, 1), (roles.Single(r => r.Role == "Batsman").PrimaryCount, roles.Single(r => r.Role == "Batsman").AlsoCount));
        Assert.Equal((0, 1), (roles.Single(r => r.Role == "Spinner").PrimaryCount, roles.Single(r => r.Role == "Spinner").AlsoCount));
        Assert.Equal((1, 0), (roles.Single(r => r.Role == "Pacer").PrimaryCount, roles.Single(r => r.Role == "Pacer").AlsoCount));
        Assert.Equal((0, 1), (roles.Single(r => r.Role == "All").PrimaryCount, roles.Single(r => r.Role == "All").AlsoCount));
    }
}
