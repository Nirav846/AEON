using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class AlsoSuitsRuleTests
{
    [Fact]
    public void UniversalHome_AppliesToAnyNonUniversalTarget()
    {
        Assert.True(AlsoSuitsRule.AppliesTo("Universal", null, "Cricket"));
        Assert.True(AlsoSuitsRule.AppliesTo("Universal", new List<string>(), "Tennis"));
    }

    [Fact]
    public void ExplicitAlsoSuits_AppliesToListedTarget()
    {
        Assert.True(AlsoSuitsRule.AppliesTo("Tennis", new List<string> { "Pickleball", "Badminton" }, "Badminton"));
        Assert.False(AlsoSuitsRule.AppliesTo("Tennis", new List<string> { "Pickleball", "Badminton" }, "Cricket"));
    }

    [Fact]
    public void OwnSport_DoesNotApply()
    {
        Assert.False(AlsoSuitsRule.AppliesTo("Cricket", new List<string> { "Cricket" }, "Cricket"));
        Assert.False(AlsoSuitsRule.AppliesTo("Universal", null, "Universal"));
    }

    [Fact]
    public void NullOrEmpty_AlsoSuits_Safe()
    {
        Assert.False(AlsoSuitsRule.AppliesTo("Tennis", null, "Cricket"));
        Assert.False(AlsoSuitsRule.AppliesTo("Tennis", new List<string>(), "Cricket"));
    }

    [Fact]
    public void UniversalTarget_NeverReceivesAlsoRows()
    {
        Assert.False(AlsoSuitsRule.AppliesTo("Cricket", new List<string> { "Universal" }, "Universal"));
        Assert.False(AlsoSuitsRule.AppliesTo("Tennis", null, "Universal"));
    }

    [Fact]
    public void Note_Text()
    {
        Assert.Equal("Universal", AlsoSuitsRule.Note("Universal"));
        Assert.Equal("Also suits - from Tennis", AlsoSuitsRule.Note("Tennis"));
    }
}
