using Aeon.Data;
using Xunit;

namespace Aeon.Data.Tests;

public class GlobalSearchTests
{
    private static Complex C(int id, string name, string sport = "Cricket", string role = "All", string category = "Hip Dom", string focus = "focus", string execution = "exec", string swap = "swap")
        => new() { Id = id, Name = name, Sport = sport, Role = role, Category = category, Focus = focus, Execution = execution, Swap = swap, Equipment = new List<string> { "Bodyweight" }, Status = "approved" };

    private static ConditioningProtocol P(int id, string name, string sport = "Cricket", string modality = "Run", string workToRest = "1:1", string? howTo = null)
        => new() { Id = id, Name = name, Sport = sport, Modality = modality, WorkToRest = workToRest, HowTo = howTo, Status = "approved" };

    private static Program Pr(int id, string name, string sport = "Cricket", string role = "All", List<string>? goals = null, string summary = "summary")
        => new() { Id = id, Name = name, Sport = sport, Role = role, Goals = goals ?? new List<string>(), Summary = summary, Status = "approved", Sessions = new List<ProgramSession>() };

    private static DayWorkout D(int id, string name, string muscleGroup, params string[] exercises)
        => new()
        {
            Id = id,
            Name = name,
            MuscleGroup = muscleGroup,
            Status = "approved",
            Blocks = new List<DayWorkoutBlock>
            {
                new() { Type = "main", Exercises = exercises.Select(e => new DayWorkoutExercise { Name = e, Rx = "3x8" }).ToList() }
            }
        };

    private static CareCard Card(string id, string area, string title, string summary, List<string>? keywords = null)
        => new() { CardId = id, AreaId = area, DisplayOrder = 1, Title = title, Summary = summary, Keywords = keywords ?? new List<string>() };

    private static Bundle B() => new()
    {
        Complexes = new List<Complex>
        {
            C(1, "Hip Hinge", focus: "posterior chain"),
            C(2, "Split Squat", focus: "quad strength"),
            C(3, "Dead Bug", focus: "core brace"),
        },
        Conditioning = new List<ConditioningProtocol>
        {
            P(10, "Tempo Run", modality: "Run", howTo: "steady effort"),
            P(11, "Bike Sprint", modality: "Bike", howTo: "all out"),
        },
        Programs = new List<Program>
        {
            Pr(20, "Power Block", goals: new List<string>{"Power"}, summary: "explosive work"),
            Pr(21, "Base Phase", goals: new List<string>{"Endurance"}, summary: "build volume"),
        },
        DayWorkouts = new List<DayWorkout>
        {
            D(30, "Push Day", "Chest", "Bench Press", "Incline Press"),
            D(31, "Leg Day", "Legs", "Back Squat"),
        },
        Care = new CareBundle
        {
            BodyAreas = new List<CareBodyArea> { new() { AreaId = "knee", Name = "Knee", DisplayOrder = 1 } },
            Cards = new List<CareCard> { Card("knee-pain", "knee", "Knee Pain", "Sore around kneecap", new List<string>{"patella","stairs"}) }
        },
        ComplexRedirects = new Dictionary<string, int> { ["99"] = 1 }
    };

    [Fact]
    public void EmptyQuery_ReturnsNothing()
    {
        var bundle = B();
        Assert.True(GlobalSearch.Search(bundle, null).IsEmpty);
        Assert.True(GlobalSearch.Search(bundle, "").IsEmpty);
        Assert.True(GlobalSearch.Search(bundle, "   ").IsEmpty);
    }

    [Fact]
    public void EveryWordMustMatch_AcrossFields()
    {
        var bundle = B();
        var result = GlobalSearch.Search(bundle, "hip chain");
        var hit = Assert.Single(result.Groups.SelectMany(g => g.Items));
        Assert.Equal(GlobalSearchKind.Complex, hit.Kind);
        Assert.Equal(1, hit.ComplexId);

        // no single record contains both words
        Assert.True(GlobalSearch.Search(bundle, "hinge squat").IsEmpty);
    }

    [Fact]
    public void Groups_ByType_WithCounts_AndOrder()
    {
        var bundle = B();
        var result = GlobalSearch.Search(bundle, "a e"); // broad-ish? better use a query matching multiple types
        // use "day" should not; pick terms that appear across types
        var r2 = GlobalSearch.Search(bundle, "run");
        Assert.Equal("Conditioning (1)", Assert.Single(r2.Groups).Header);

        var r3 = GlobalSearch.Search(new Bundle
        {
            Complexes = new List<Complex> { C(1, "Run Prep", focus: "run") },
            Conditioning = new List<ConditioningProtocol> { P(10, "Tempo Run", modality: "Run") },
            Programs = new List<Program> { Pr(20, "Run Block", summary: "run more") },
            DayWorkouts = new List<DayWorkout> { D(30, "Run Day", "Conditioning", "Run Drill") },
            Care = new CareBundle { BodyAreas = new List<CareBodyArea>{ new(){ AreaId="a", Name="Ankle", DisplayOrder=1 } }, Cards = new List<CareCard>{ Card("c1","a","Run Ready", "run prep") } }
        }, "run");

        Assert.Equal(new[] { "Complexes", "Conditioning", "Programs", "Day workouts", "Care cards" }, r3.Groups.Select(g => g.Label).ToArray());
        Assert.All(r3.Groups, g => Assert.Equal(1, g.TotalCount));
    }

    [Fact]
    public void ComplexRanking_ReusesNamePriority()
    {
        var bundle = new Bundle
        {
            Complexes = new List<Complex>
            {
                C(1, "Core Brace", focus: "press power"),
                C(2, "Press Power", focus: "core"),
            }
        };
        var result = GlobalSearch.Search(bundle, "press");
        var group = Assert.Single(result.Groups);
        Assert.Equal(2, group.Items[0].ComplexId); // name match ranks before focus-only
        Assert.Equal("name", group.Items[0].MatchedIn);
    }

    [Fact]
    public void CapsPerGroup_AndShowAllCanUseUncapped()
    {
        var complexes = Enumerable.Range(1, 8).Select(i => C(i, $"Squat {i}", focus: "legs")).ToList();
        var bundle = new Bundle { Complexes = complexes };
        var capped = GlobalSearch.Search(bundle, "squat", capPerGroup: 5);
        var group = Assert.Single(capped.Groups);
        Assert.Equal(8, group.TotalCount);
        Assert.Equal(5, group.Items.Count);
        Assert.True(group.HasMore);

        var all = GlobalSearch.Search(bundle, "squat", capPerGroup: 100);
        Assert.Equal(8, Assert.Single(all.Groups).Items.Count);
    }

    [Fact]
    public void SearchesConditioning_Program_DayWorkout_Care()
    {
        var bundle = B();

        var cond = GlobalSearch.Search(bundle, "steady");
        var condHit = Assert.Single(Assert.Single(cond.Groups).Items);
        Assert.Equal(GlobalSearchKind.Conditioning, condHit.Kind);
        Assert.Equal(10, condHit.ConditioningId);
        Assert.Equal("how to", condHit.MatchedIn);

        var prog = GlobalSearch.Search(bundle, "explosive");
        var progHit = Assert.Single(Assert.Single(prog.Groups).Items);
        Assert.Equal(GlobalSearchKind.Program, progHit.Kind);
        Assert.Equal(20, progHit.ProgramId);

        var day = GlobalSearch.Search(bundle, "incline");
        var dayHit = Assert.Single(Assert.Single(day.Groups).Items);
        Assert.Equal(GlobalSearchKind.DayWorkout, dayHit.Kind);
        Assert.Equal(30, dayHit.DayWorkoutId);
        Assert.Equal("exercise", dayHit.MatchedIn);

        var care = GlobalSearch.Search(bundle, "stairs");
        var careHit = Assert.Single(Assert.Single(care.Groups).Items);
        Assert.Equal(GlobalSearchKind.CareCard, careHit.Kind);
        Assert.Equal("knee-pain", careHit.CareCardId);
        Assert.Equal("keyword", careHit.MatchedIn);
    }

    [Fact]
    public void DayWorkouts_MatchSportsAndSportNotesText()
    {
        var courtWorkout = D(73, "Court: Lateral Push-Off and Brake", "Court", "Lateral Bound to Stick") with
        {
            Sports = new List<string> { "Tennis", "Pickleball", "Badminton" },
            Blocks = new List<DayWorkoutBlock>
            {
                new()
                {
                    Type = "main",
                    Exercises = new List<DayWorkoutExercise>
                    {
                        new()
                        {
                            Name = "Lateral Bound to Stick",
                            Rx = "4 x 3",
                            SportNotes = new Dictionary<string, string>
                            {
                                ["Pickleball"] = "Short bound, land low in ready position"
                            }
                        }
                    }
                }
            }
        };
        var bySport = new Bundle { DayWorkouts = new List<DayWorkout> { courtWorkout } };

        var sportHit = Assert.Single(Assert.Single(GlobalSearch.Search(bySport, "Badminton").Groups).Items);
        Assert.Equal(GlobalSearchKind.DayWorkout, sportHit.Kind);
        Assert.Equal(73, sportHit.DayWorkoutId);
        Assert.Equal("sport", sportHit.MatchedIn);

        var noteHit = Assert.Single(Assert.Single(GlobalSearch.Search(bySport, "ready position").Groups).Items);
        Assert.Equal(73, noteHit.DayWorkoutId);
        Assert.Equal("sport note", noteHit.MatchedIn);

        // Real published bundle: sport search finds Court workouts (count derived from data).
        var root = RepoRoot();
        var json = File.ReadAllText(Path.Combine(root, "build", "app-bundle.json"));
        var bundle = System.Text.Json.JsonSerializer.Deserialize<Bundle>(
            json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var expectedCourt = File.ReadLines(Path.Combine(root, "data", "day_workouts.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => System.Text.Json.JsonSerializer.Deserialize<DayWorkout>(l, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!)
            .Count(w => w.Status == "approved" && w.MuscleGroup == "Court");
        var real = GlobalSearch.Search(bundle, "Pickleball", capPerGroup: 100);
        var dayGroup = real.Groups.Single(g => g.Kind == GlobalSearchKind.DayWorkout);
        Assert.Equal(expectedCourt, dayGroup.TotalCount);
        Assert.All(dayGroup.Items, h => Assert.Contains("Court:", h.Title));
    }

    [Fact]
    public void ComplexRedirect_FollowsToTarget()
    {
        var bundle = B();
        // redirect 99 -> 1 exists; resolver should follow.
        var (complex, redirected) = ComplexResolver.Resolve(bundle.Complexes, bundle.ComplexRedirects, 99);
        Assert.True(redirected);
        Assert.NotNull(complex);
        Assert.Equal(1, complex!.Id);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException();
    }
}
