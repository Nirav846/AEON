using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class SportVisibilityTests
{
    private static IPreferences Prefs() => new TestPreferences();

    private sealed class TestPreferences : IPreferences
    {
        private readonly Dictionary<string, string> _store = new();

        public string Get(string key, string defaultValue = "") => _store.TryGetValue(key, out var v) ? v : defaultValue;
        public void Set(string key, string value) => _store[key] = value;
        public void Remove(string key) => _store.Remove(key);
        public void Clear() => _store.Clear();
        public bool ContainsKey(string key) => _store.ContainsKey(key);
    }

    [Fact]
    public void Default_EmptyPrefs_NoSportsHidden()
    {
        var prefs = Prefs();
        Assert.False(SportVisibility.IsSportHidden(prefs, "Cricket"));
        Assert.False(SportVisibility.IsSportHidden(prefs, "Tennis"));
        Assert.False(SportVisibility.IsRoleHidden(prefs, "Cricket", "Batsman"));
        Assert.False(SportVisibility.IsRoleHidden(prefs, "Cricket", "All"));
    }

    [Fact]
    public void SaveAndLoad_HiddenSports()
    {
        var prefs = Prefs();
        var hidden = new HashSet<string> { "Cricket", "Tennis" };
        SportVisibility.SaveHiddenSports(prefs, hidden);

        var loaded = SportVisibility.GetHiddenSports(prefs);
        Assert.Equal(2, loaded.Count);
        Assert.Contains("Cricket", loaded);
        Assert.Contains("Tennis", loaded);
    }

    [Fact]
    public void SaveAndLoad_HiddenRoles()
    {
        var prefs = Prefs();
        var hidden = new HashSet<string> { "Cricket|Batsman", "Cricket|Spinner" };
        SportVisibility.SaveHiddenRoles(prefs, hidden);

        var loaded = SportVisibility.GetHiddenRoles(prefs);
        Assert.Equal(2, loaded.Count);
        Assert.Contains("Cricket|Batsman", loaded);
        Assert.Contains("Cricket|Spinner", loaded);
    }

    [Fact]
    public void IsRoleHidden_AllIsNeverHidden()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenRoles(prefs, new HashSet<string> { "Cricket|All" });
        Assert.False(SportVisibility.IsRoleHidden(prefs, "Cricket", "All"));
    }

    [Fact]
    public void IsComplexVisible_OwnSportHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket" });

        var complex = new Complex { Id = 1, Sport = "Cricket", Role = "Batsman", Category = "Hip Dom" };
        Assert.False(SportVisibility.IsComplexVisible(prefs, complex, "Cricket", "Batsman"));
    }

    [Fact]
    public void IsComplexVisible_OwnSportVisible_ReturnsTrue()
    {
        var prefs = Prefs();

        var complex = new Complex { Id = 1, Sport = "Cricket", Role = "Batsman", Category = "Hip Dom" };
        Assert.True(SportVisibility.IsComplexVisible(prefs, complex, "Cricket", "Batsman"));
    }

    [Fact]
    public void IsComplexVisible_RoleHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenRoles(prefs, new HashSet<string> { "Cricket|Batsman" });

        var complex = new Complex { Id = 1, Sport = "Cricket", Role = "Batsman", Category = "Hip Dom" };
        Assert.False(SportVisibility.IsComplexVisible(prefs, complex, "Cricket", "Batsman"));
    }

    [Fact]
    public void IsComplexVisible_OtherSportAlsoSuits_NotFilteredByOwnSportHidden()
    {
        // A complex from Tennis that also_suits Cricket - if Tennis is hidden,
        // it should still be visible under Cricket via also_suits (browse queries handle this)
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Tennis" });

        var complex = new Complex { Id = 1, Sport = "Tennis", Role = "All", Category = "Hip Dom", AlsoSuits = new List<string> { "Cricket" } };
        // The complex's OWN sport is Tennis, so when targetSport = Tennis it's hidden
        Assert.False(SportVisibility.IsComplexVisible(prefs, complex, "Tennis", "All"));
        // When targetSport = Cricket, it's NOT the complex's own sport, so visible via also_suits
        // (IsComplexVisible returns true because we don't filter cross-sport also_suits here - browse queries do)
        Assert.True(SportVisibility.IsComplexVisible(prefs, complex, "Cricket", "All"));
    }

    [Fact]
    public void IsConditioningVisible_OwnSportHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket" });

        var proto = new ConditioningProtocol { Id = 1, Sport = "Cricket", Modality = "HIIT" };
        Assert.False(SportVisibility.IsConditioningVisible(prefs, proto, "Cricket"));
    }

    [Fact]
    public void IsConditioningVisible_OtherSportAlsoSuits_NotFilteredByOwnSportHidden()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Tennis" });

        var proto = new ConditioningProtocol { Id = 1, Sport = "Tennis", Modality = "HIIT", AlsoSuits = new List<string> { "Cricket" } };
        Assert.False(SportVisibility.IsConditioningVisible(prefs, proto, "Tennis"));
        Assert.True(SportVisibility.IsConditioningVisible(prefs, proto, "Cricket"));
    }

    [Fact]
    public void IsProgramVisible_OwnSportHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket" });

        var program = new Program { Id = 1, Sport = "Cricket", Role = "Batsman" };
        Assert.False(SportVisibility.IsProgramVisible(prefs, program, "Cricket", "Batsman"));
    }

    [Fact]
    public void IsProgramVisible_RoleHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenRoles(prefs, new HashSet<string> { "Cricket|Batsman" });

        var program = new Program { Id = 1, Sport = "Cricket", Role = "Batsman" };
        Assert.False(SportVisibility.IsProgramVisible(prefs, program, "Cricket", "Batsman"));
    }

    [Fact]
    public void IsDayWorkoutVisible_NoSports_AlwaysVisible()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket", "Tennis" });

        var workout = new DayWorkout { Id = 1, Name = "Test", Sports = new List<string>() };
        Assert.True(SportVisibility.IsDayWorkoutVisible(prefs, workout));

        workout = new DayWorkout { Id = 1, Name = "Test", Sports = new List<string>() };
        Assert.True(SportVisibility.IsDayWorkoutVisible(prefs, workout));
    }

    [Fact]
    public void IsDayWorkoutVisible_WithSports_VisibleIfAnySportVisible()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket" });

        var workout = new DayWorkout { Id = 1, Name = "Test", Sports = new List<string> { "Cricket", "Tennis" } };
        Assert.True(SportVisibility.IsDayWorkoutVisible(prefs, workout));
    }

    [Fact]
    public void IsDayWorkoutVisible_WithSports_AllHidden_ReturnsFalse()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket", "Tennis" });

        var workout = new DayWorkout { Id = 1, Name = "Test", Sports = new List<string> { "Cricket", "Tennis" } };
        Assert.False(SportVisibility.IsDayWorkoutVisible(prefs, workout));
    }

    [Fact]
    public void GetVisibleDayWorkoutSports_ReturnsVisibleOnly()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Cricket" });

        var workout = new DayWorkout { Id = 1, Name = "Test", Sports = new List<string> { "Cricket", "Tennis" } };
        var visible = SportVisibility.GetVisibleDayWorkoutSports(prefs, workout);
        Assert.Equal(["Tennis"], visible);
    }

    [Fact]
    public void FilterSportOptions_HidesHiddenSportsAndRoles()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Tennis" });
        SportVisibility.SaveHiddenRoles(prefs, new HashSet<string> { "Cricket|Batsman" });

        var options = new List<BrowseChip>
        {
            new("All", "All", 10),
            new("Cricket", "Cricket", 5),
            new("Cricket · Batsman", "Cricket · Batsman", 2),
            new("Cricket · Pacer", "Cricket · Pacer", 3),
            new("Tennis", "Tennis", 4),
            new("Tennis · All", "Tennis · All", 4)
        };

        var filtered = SportVisibility.FilterSportOptions(prefs, options);
        var keys = filtered.Select(c => c.Key).ToArray();

        Assert.Contains("All", keys);
        Assert.Contains("Cricket", keys);
        Assert.Contains("Cricket · Pacer", keys);
        Assert.DoesNotContain("Cricket · Batsman", keys);
        Assert.DoesNotContain("Tennis", keys);
        Assert.DoesNotContain("Tennis · All", keys);
    }

    [Fact]
    public void FilterSportRows_HidesHiddenSports()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Tennis" });

        var rows = new List<SportRow>
        {
            new("Cricket", 5, 0),
            new("Tennis", 3, 1),
            new("Pickleball", 2, 0)
        };

        var filtered = SportVisibility.FilterSportRows(prefs, rows);
        Assert.Equal(["Cricket", "Pickleball"], filtered.Select(r => r.Name).ToArray());
    }

    [Fact]
    public void FilterRoleRows_HidesHiddenRoles_AllAlwaysVisible()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenRoles(prefs, new HashSet<string> { "Cricket|Batsman" });

        var rows = new List<RoleRow>
        {
            new("All", 5, 0),
            new("Batsman", 2, 1),
            new("Pacer", 3, 0),
            new("Spinner", 1, 0)
        };

        var filtered = SportVisibility.FilterRoleRows(prefs, "Cricket", rows);
        var roles = filtered.Select(r => r.Role).ToArray();

        Assert.Contains("All", roles);
        Assert.Contains("Pacer", roles);
        Assert.Contains("Spinner", roles);
        Assert.DoesNotContain("Batsman", roles);
    }

    [Fact]
    public void FilterConditioningSportRows_HidesHiddenSports()
    {
        var prefs = Prefs();
        SportVisibility.SaveHiddenSports(prefs, new HashSet<string> { "Tennis" });

        var rows = new List<ConditioningSportRow>
        {
            new("Cricket", 5, 0),
            new("Tennis", 3, 1),
            new("Pickleball", 2, 0)
        };

        var filtered = SportVisibility.FilterConditioningSportRows(prefs, rows);
        Assert.Equal(["Cricket", "Pickleball"], filtered.Select(r => r.Name).ToArray());
    }

    [Fact]
    public void NormalizeSelection_ValidKey_ReturnsKey()
    {
        var options = new List<BrowseChip> { new("All", "All", 5), new("Cricket", "Cricket", 3) };
        var result = SportVisibility.NormalizeSelection("Cricket", options);
        Assert.Equal("Cricket", result);
    }

    [Fact]
    public void NormalizeSelection_InvalidKey_ReturnsFirst()
    {
        var options = new List<BrowseChip> { new("All", "All", 5), new("Cricket", "Cricket", 3) };
        var result = SportVisibility.NormalizeSelection("Tennis", options);
        Assert.Equal("All", result);
    }

    [Fact]
    public void NormalizeSportSelection_ValidKey_ReturnsKey()
    {
        var rows = new List<SportRow> { new("Cricket", 5, 0), new("Tennis", 3, 1) };
        var result = SportVisibility.NormalizeSportSelection("Cricket", rows);
        Assert.Equal("Cricket", result);
    }

    [Fact]
    public void NormalizeSportSelection_InvalidKey_ReturnsAll()
    {
        var rows = new List<SportRow> { new("Cricket", 5, 0), new("Tennis", 3, 1) };
        var result = SportVisibility.NormalizeSportSelection("Pickleball", rows);
        Assert.Equal("All", result);
    }

    [Fact]
    public void NormalizeRoleSelection_ValidKey_ReturnsKey()
    {
        var rows = new List<RoleRow> { new("All", 5, 0), new("Batsman", 2, 1) };
        var result = SportVisibility.NormalizeRoleSelection("Batsman", rows);
        Assert.Equal("Batsman", result);
    }

    [Fact]
    public void NormalizeRoleSelection_InvalidKey_ReturnsAll()
    {
        var rows = new List<RoleRow> { new("All", 5, 0), new("Batsman", 2, 1) };
        var result = SportVisibility.NormalizeRoleSelection("WK", rows);
        Assert.Equal("All", result);
    }

    [Fact]
    public void NormalizeConditioningSportSelection_ValidKey_ReturnsKey()
    {
        var rows = new List<ConditioningSportRow> { new("Cricket", 5, 0), new("Tennis", 3, 1) };
        var result = SportVisibility.NormalizeConditioningSportSelection("Cricket", rows);
        Assert.Equal("Cricket", result);
    }

    [Fact]
    public void NormalizeConditioningSportSelection_InvalidKey_ReturnsAll()
    {
        var rows = new List<ConditioningSportRow> { new("Cricket", 5, 0), new("Tennis", 3, 1) };
        var result = SportVisibility.NormalizeConditioningSportSelection("Pickleball", rows);
        Assert.Equal("All", result);
    }

    [Fact]
    public void NormalizeDayMuscleSelection_ValidKey_ReturnsKey()
    {
        var options = new List<BrowseChip> { new("All", "All", 5), new("Chest", "Chest", 3) };
        var result = SportVisibility.NormalizeDayMuscleSelection("Chest", options);
        Assert.Equal("Chest", result);
    }

    [Fact]
    public void NormalizeDayMuscleSelection_InvalidKey_ReturnsFirst()
    {
        var options = new List<BrowseChip> { new("All", "All", 5), new("Chest", "Chest", 3) };
        var result = SportVisibility.NormalizeDayMuscleSelection("Legs", options);
        Assert.Equal("All", result);
    }
}