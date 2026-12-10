using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class ConditioningBrowseQueryTests
{
    private static ConditioningProtocol P(int id, string name, string sport, string modality, List<string>? alsoSuits = null)
        => new() { Id = id, Name = name, Sport = sport, Modality = modality, WorkToRest = "-", Status = "approved", AlsoSuits = alsoSuits };

    [Fact]
    public void Sports_PrimaryOnly_LabelHasNoAlso()
    {
        var list = new[] { P(1, "A", "Cricket", "Field"), P(2, "B", "Cricket", "Field") };
        var rows = ConditioningBrowseQuery.Sports(list);
        var cricket = Assert.Single(rows);
        Assert.Equal("Cricket", cricket.Name);
        Assert.Equal(2, cricket.PrimaryCount);
        Assert.Equal(0, cricket.AlsoCount);
        Assert.Equal("2 protocols", cricket.CountLabel);
    }

    [Fact]
    public void Sports_CountsPrimaryAndAlso()
    {
        var list = new[]
        {
            P(1, "A", "Cricket", "Field"),
            P(2, "U", "Universal", "Treadmill"),
            P(3, "B", "Tennis", "Court", alsoSuits: new() { "Cricket" }),
        };
        var rows = ConditioningBrowseQuery.Sports(list).ToDictionary(r => r.Name);
        Assert.Equal(1, rows["Cricket"].PrimaryCount);
        Assert.Equal(2, rows["Cricket"].AlsoCount); // universal + tennis-also
        Assert.Equal("1 + 2 also", rows["Cricket"].CountLabel);
    }

    [Fact]
    public void UniversalSport_ShowsOnlyPrimary()
    {
        var list = new[]
        {
            P(1, "U1", "Universal", "Treadmill"),
            P(2, "C1", "Cricket", "Field", alsoSuits: new() { "Universal" }), // should not count as Universal also
        };
        var rows = ConditioningBrowseQuery.Sports(list).ToDictionary(r => r.Name);
        Assert.Equal(1, rows["Universal"].PrimaryCount);
        Assert.Equal(0, rows["Universal"].AlsoCount);
        var protocols = ConditioningBrowseQuery.Protocols(list, "Universal", "Treadmill");
        Assert.Single(protocols);
        Assert.False(protocols[0].IsAlsoSuit);
    }

    [Fact]
    public void Universal_AppearsUnderOtherSport_InRightModality_WithBadge()
    {
        var list = new[]
        {
            P(1, "U1", "Universal", "Treadmill"),
            P(2, "C1", "Cricket", "Field"),
        };
        var mods = ConditioningBrowseQuery.Modalities(list, "Cricket");
        Assert.Contains(mods, m => m.Modality == "Treadmill" && m.PrimaryCount == 0 && m.AlsoCount == 1);
        var protos = ConditioningBrowseQuery.Protocols(list, "Cricket", "Treadmill");
        var item = Assert.Single(protos);
        Assert.True(item.IsAlsoSuit);
        Assert.Equal("Universal", item.AlsoSuitsNote);
    }

    [Fact]
    public void AlsoSuits_AppearsUnderTargetSport_WithBadge()
    {
        var list = new[] { P(1, "T1", "Tennis", "Court", alsoSuits: new() { "Pickleball", "Badminton" }) };
        var protos = ConditioningBrowseQuery.Protocols(list, "Pickleball", "Court");
        var item = Assert.Single(protos);
        Assert.True(item.IsAlsoSuit);
        Assert.Equal("Also suits - from Tennis", item.AlsoSuitsNote);
    }

    [Fact]
    public void AlsoSuits_DoesNotAppearUnderOwnSportAsAlso()
    {
        var list = new[] { P(1, "T1", "Tennis", "Court", alsoSuits: new() { "Pickleball" }) };
        var protos = ConditioningBrowseQuery.Protocols(list, "Tennis", "Court");
        var item = Assert.Single(protos);
        Assert.False(item.IsAlsoSuit);
    }

    [Fact]
    public void Protocols_PrimaryFirst_ThenAlso_IdOrderedWithinGroup()
    {
        var list = new[]
        {
            P(1, "Zulu", "Cricket", "Field"),
            P(2, "Alpha", "Cricket", "Field"),
            P(3, "Mike", "Universal", "Field"),
            P(4, "Bravo", "Tennis", "Field", alsoSuits: new() { "Cricket" }),
        };
        var protos = ConditioningBrowseQuery.Protocols(list, "Cricket", "Field");
        // Id order within each group (primary first, then also) to preserve pre-also-suits behavior.
        Assert.Equal(new[] { "Zulu", "Alpha", "Mike", "Bravo" }, protos.Select(p => p.Protocol.Name).ToArray());
        Assert.Equal(new[] { false, false, true, true }, protos.Select(p => p.IsAlsoSuit).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4 }, protos.Select(p => p.Protocol.Id).ToArray());
    }

    [Fact]
    public void Dedupe_ById()
    {
        // malformed duplicate entry should not appear twice
        var dup = P(1, "A", "Tennis", "Court", alsoSuits: new() { "Cricket" });
        var list = new[] { dup, dup };
        var protos = ConditioningBrowseQuery.Protocols(list, "Cricket", "Court");
        Assert.Single(protos);
    }

    [Fact]
    public void NullOrEmpty_AlsoSuits_Safe()
    {
        var list = new[] { P(1, "A", "Tennis", "Court", alsoSuits: null), P(2, "B", "Tennis", "Court", alsoSuits: new()) };
        var protos = ConditioningBrowseQuery.Protocols(list, "Cricket", "Court");
        Assert.Empty(protos);
        var sports = ConditioningBrowseQuery.Sports(list);
        Assert.DoesNotContain(sports, s => s.Name == "Cricket");
    }

    [Fact]
    public void Modalities_Ordering_Ordinal()
    {
        var list = new[] { P(1, "A", "Cricket", "Treadmill"), P(2, "B", "Cricket", "Court"), P(3, "C", "Cricket", "Field") };
        var mods = ConditioningBrowseQuery.Modalities(list, "Cricket").Select(m => m.Modality).ToArray();
        Assert.Equal(new[] { "Court", "Field", "Treadmill" }, mods);
    }
}
