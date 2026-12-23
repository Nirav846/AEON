using System;

namespace Aeon.Data;

public static class GlobalSearch
{
    public const int DefaultCapPerGroup = 5;

    public static GlobalSearchResult Search(Bundle? bundle, string? query, int capPerGroup = DefaultCapPerGroup)
    {
        return Search(bundle, query, (IPreferences?)null, capPerGroup);
    }

    public static GlobalSearchResult Search(Bundle? bundle, string? query, IPreferences? prefs, int capPerGroup = DefaultCapPerGroup)
    {
        if (bundle is null) return GlobalSearchResult.Empty;
        var terms = Terms(query);
        if (terms.Count == 0) return GlobalSearchResult.Empty;
        if (capPerGroup < 1) capPerGroup = DefaultCapPerGroup;

        var groups = new List<GlobalSearchGroup>();

        Add(groups, GlobalSearchKind.Complex, "Complexes", SearchComplexes(bundle, terms, prefs), capPerGroup);
        Add(groups, GlobalSearchKind.Conditioning, "Conditioning", SearchConditioning(bundle, terms, prefs), capPerGroup);
        Add(groups, GlobalSearchKind.Program, "Programs", SearchPrograms(bundle, terms, prefs), capPerGroup);
        Add(groups, GlobalSearchKind.DayWorkout, "Day workouts", SearchDayWorkouts(bundle, terms, prefs), capPerGroup);
        Add(groups, GlobalSearchKind.CareCard, "Care cards", SearchCareCards(bundle, terms, prefs), capPerGroup);

        return groups.Count == 0 ? GlobalSearchResult.Empty : new GlobalSearchResult(groups);
    }

    public static IReadOnlyList<string> Terms(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        return query!
            .Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static bool MatchesAllTerms(IReadOnlyList<string> terms, params string?[] fields)
        => MatchesAllTerms(terms, (IEnumerable<string?>)fields);

    internal static bool MatchesAllTerms(IReadOnlyList<string> terms, IEnumerable<string?> fields)
    {
        var hay = fields.Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
        if (hay.Count == 0) return false;
        foreach (var term in terms)
        {
            var found = false;
            foreach (var field in hay)
            {
                if (field!.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            if (!found) return false;
        }
        return true;
    }

    internal static string? FirstMatchedField(IReadOnlyList<string> terms, params (string Label, string? Value)[] fields)
    {
        foreach (var term in terms)
        {
            foreach (var field in fields)
            {
                if (!string.IsNullOrWhiteSpace(field.Value)
                    && field.Value!.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    return field.Label;
                }
            }
        }
        return null;
    }

    private static void Add(List<GlobalSearchGroup> groups, string kind, string label, List<GlobalSearchHit> hits, int cap)
    {
        if (hits.Count == 0) return;
        groups.Add(new GlobalSearchGroup(kind, label, hits.Count, hits.Take(cap).ToList()));
    }

    private static List<GlobalSearchHit> SearchComplexes(Bundle bundle, IReadOnlyList<string> terms)
    {
        return SearchComplexes(bundle, terms, (IPreferences?)null);
    }

    private static List<GlobalSearchHit> SearchComplexes(Bundle bundle, IReadOnlyList<string> terms, IPreferences? prefs)
    {
        var list = new List<GlobalSearchHit>();
        foreach (var c in bundle.Complexes ?? new List<Complex>())
        {
            if (c is null) continue;
            if (prefs is not null && !SportVisibility.IsComplexVisible(prefs, c, c.Sport, c.Role)) continue;
            var matched = MatchComplexField(terms, c);
            if (matched is null) continue;
            var score = ScoreComplex(terms, c);
            var subtitle = $"{c.Sport} - {c.Role} - {c.Category}";
            list.Add(new GlobalSearchHit(GlobalSearchKind.Complex, $"complex:{c.Id}", c.Name ?? string.Empty, subtitle, matched, score, ComplexId: c.Id));
        }
        return Order(list);
    }

    private static string? MatchComplexField(IReadOnlyList<string> terms, Complex c)
    {
        foreach (var term in terms)
        {
            var field = ComplexSearch.MatchField(term, c);
            if (field is null) return null;
        }
        // report best field by priority for first term that matches there
        foreach (var label in new[] { "name", "focus", "category", "goals", "muscles", "execution", "swap", "equipment" })
        {
            if (FieldMatchesAnyTerm(label, terms, c)) return label;
        }
        return "match";
    }

    private static bool FieldMatchesAnyTerm(string label, IReadOnlyList<string> terms, Complex c)
    {
        foreach (var term in terms)
        {
            if (string.Equals(ComplexSearch.MatchField(term, c), label, StringComparison.Ordinal)) return true;
            // MatchField returns first field for term; also check direct field for this label.
            if (LabelContains(label, c, term)) return true;
        }
        return false;
    }

    private static bool LabelContains(string label, Complex c, string term)
    {
        bool Has(string? s) => s is not null && s.Contains(term, StringComparison.OrdinalIgnoreCase);
        return label switch
        {
            "name" => Has(c.Name),
            "focus" => Has(c.Focus),
            "category" => Has(c.Category),
            "goals" => c.Goals is not null && c.Goals.Any(Has),
            "muscles" => Has(c.Muscles),
            "execution" => Has(c.Execution),
            "swap" => Has(c.Swap),
            "equipment" => c.Equipment is not null && c.Equipment.Any(Has),
            _ => false
        };
    }

    private static int ScoreComplex(IReadOnlyList<string> terms, Complex c)
    {
        // lower is better. name best.
        var score = 100;
        foreach (var term in terms)
        {
            if (LabelContains("name", c, term)) score -= 20;
            else if (LabelContains("focus", c, term)) score -= 10;
            else if (LabelContains("category", c, term)) score -= 8;
            else if (LabelContains("goals", c, term)) score -= 7;
            else if (LabelContains("muscles", c, term)) score -= 6;
            else if (LabelContains("execution", c, term)) score -= 4;
            else if (LabelContains("swap", c, term)) score -= 3;
            else if (LabelContains("equipment", c, term)) score -= 2;
        }
        // tie-breaker: exact/starts-with name
        var name = c.Name ?? string.Empty;
        var q = string.Join(" ", terms);
        if (name.Equals(q, StringComparison.OrdinalIgnoreCase)) score -= 30;
        else if (name.StartsWith(q, StringComparison.OrdinalIgnoreCase)) score -= 10;
        return score;
    }

    private static List<GlobalSearchHit> SearchConditioning(Bundle bundle, IReadOnlyList<string> terms)
    {
        return SearchConditioning(bundle, terms, (IPreferences?)null);
    }

    private static List<GlobalSearchHit> SearchConditioning(Bundle bundle, IReadOnlyList<string> terms, IPreferences? prefs)
    {
        var list = new List<GlobalSearchHit>();
        foreach (var p in bundle.Conditioning ?? new List<ConditioningProtocol>())
        {
            if (p is null) continue;
            if (prefs is not null && !SportVisibility.IsConditioningVisible(prefs, p, p.Sport)) continue;
            if (!MatchesAllTerms(terms, p.Name, p.Modality, p.Sport, p.HowTo)) continue;
            var matched = FirstMatchedField(terms,
                ("name", p.Name),
                ("modality", p.Modality),
                ("sport", p.Sport),
                ("how to", p.HowTo)) ?? "match";
            var score = ScoreText(terms, p.Name, p.Modality, p.Sport, p.HowTo);
            var subtitle = $"{p.Sport} - {p.Modality}";
            list.Add(new GlobalSearchHit(GlobalSearchKind.Conditioning, $"conditioning:{p.Id}", p.Name ?? string.Empty, subtitle, matched, score, ConditioningId: p.Id));
        }
        return Order(list);
    }

    private static List<GlobalSearchHit> SearchPrograms(Bundle bundle, IReadOnlyList<string> terms)
    {
        return SearchPrograms(bundle, terms, (IPreferences?)null);
    }

    private static List<GlobalSearchHit> SearchPrograms(Bundle bundle, IReadOnlyList<string> terms, IPreferences? prefs)
    {
        var list = new List<GlobalSearchHit>();
        foreach (var p in bundle.Programs ?? new List<Program>())
        {
            if (p is null) continue;
            if (prefs is not null && !SportVisibility.IsProgramVisible(prefs, p, p.Sport, p.Role)) continue;
            var goalText = p.Goals is null ? null : string.Join(" ", p.Goals);
            var weekRules = p.WeekRules is null ? null : string.Join(" ", p.WeekRules);
            var exerciseNames = (p.Sessions ?? new List<ProgramSession>())
                .SelectMany(s => s.Entries ?? new List<ProgramEntry>())
                .Select(e => e.Name ?? string.Empty)
                .Where(n => !string.IsNullOrWhiteSpace(n));
            var exerciseText = string.Join(" ", exerciseNames);
            if (!MatchesAllTerms(terms, p.Name, p.Sport, p.Role, goalText, p.Summary, weekRules, exerciseText)) continue;
            var matched = FirstMatchedField(terms,
                ("name", p.Name),
                ("sport", p.Sport),
                ("role", p.Role),
                ("goals", goalText),
                ("summary", p.Summary),
                ("week rules", weekRules),
                ("exercise", exerciseText)) ?? "match";
            var score = ScoreText(terms, p.Name, p.Sport, p.Role, goalText, p.Summary, weekRules, exerciseText);
            var subtitle = $"{p.Sport} - {p.Role}";
            list.Add(new GlobalSearchHit(GlobalSearchKind.Program, $"program:{p.Id}", p.Name ?? string.Empty, subtitle, matched, score, ProgramId: p.Id));
        }
        return Order(list);
    }

    private static List<GlobalSearchHit> SearchDayWorkouts(Bundle bundle, IReadOnlyList<string> terms)
    {
        return SearchDayWorkouts(bundle, terms, (IPreferences?)null);
    }

    private static List<GlobalSearchHit> SearchDayWorkouts(Bundle bundle, IReadOnlyList<string> terms, IPreferences? prefs)
    {
        var list = new List<GlobalSearchHit>();
        foreach (var w in bundle.DayWorkouts ?? new List<DayWorkout>())
        {
            if (w is null) continue;
            if (prefs is not null && !SportVisibility.IsDayWorkoutVisible(prefs, w)) continue;
            var exercises = (w.Blocks ?? new List<DayWorkoutBlock>())
                .SelectMany(b => b.Exercises ?? new List<DayWorkoutExercise>())
                .Where(e => e is not null)
                .ToList();
            var exerciseText = string.Join(" ", exercises
                .Select(e => e.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n)));
            var sportsText = w.Sports is null ? null : string.Join(" ", w.Sports);
            var sportNotesText = string.Join(" ", exercises
                .SelectMany(e => e.SportNotes?.Values ?? (IEnumerable<string>)Array.Empty<string>())
                .Where(n => !string.IsNullOrWhiteSpace(n)));
            if (!MatchesAllTerms(terms, w.Name, w.MuscleGroup, exerciseText, sportsText, sportNotesText)) continue;
            var matched = FirstMatchedField(terms,
                ("name", w.Name),
                ("group", w.MuscleGroup),
                ("exercise", exerciseText),
                ("sport", sportsText),
                ("sport note", sportNotesText)) ?? "match";
            var score = ScoreText(terms, w.Name, w.MuscleGroup, exerciseText, sportsText, sportNotesText);
            var subtitle = w.MuscleGroup ?? string.Empty;
            list.Add(new GlobalSearchHit(GlobalSearchKind.DayWorkout, $"day_workout:{w.Id}", w.Name ?? string.Empty, subtitle, matched, score, DayWorkoutId: w.Id));
        }
        return Order(list);
    }

    private static List<GlobalSearchHit> SearchCareCards(Bundle bundle, IReadOnlyList<string> terms)
    {
        return SearchCareCards(bundle, terms, (IPreferences?)null);
    }

    private static List<GlobalSearchHit> SearchCareCards(Bundle bundle, IReadOnlyList<string> terms, IPreferences? prefs)
    {
        var list = new List<GlobalSearchHit>();
        var areaNames = (bundle.Care?.BodyAreas ?? new List<CareBodyArea>())
            .Where(a => a is not null)
            .ToDictionary(a => a.AreaId ?? string.Empty, a => a.Name ?? string.Empty, StringComparer.Ordinal);

        foreach (var c in bundle.Care?.Cards ?? new List<CareCard>())
        {
            if (c is null) continue;
            areaNames.TryGetValue(c.AreaId ?? string.Empty, out var areaName);
            var keywordText = c.Keywords is null ? null : string.Join(" ", c.Keywords);
            if (!MatchesAllTerms(terms, c.Title, c.Summary, keywordText, areaName)) continue;
            var matched = FirstMatchedField(terms,
                ("title", c.Title),
                ("summary", c.Summary),
                ("keyword", keywordText),
                ("area", areaName)) ?? "match";
            var score = ScoreText(terms, c.Title, c.Summary, keywordText, areaName);
            var subtitle = string.IsNullOrWhiteSpace(areaName) ? "Care" : $"Care - {areaName}";
            list.Add(new GlobalSearchHit(GlobalSearchKind.CareCard, $"care_card:{c.CardId}", c.Title ?? string.Empty, subtitle, matched, score, CareCardId: c.CardId));
        }
        return Order(list);
    }

    private static int ScoreText(IReadOnlyList<string> terms, params string?[] fields)
    {
        // lower is better. earlier fields are more important.
        var score = 100;
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            if (string.IsNullOrWhiteSpace(field)) continue;
            var weight = Math.Max(1, 12 - (i * 3));
            foreach (var term in terms)
            {
                if (field!.Contains(term, StringComparison.OrdinalIgnoreCase)) score -= weight;
            }
        }
        var primary = fields.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f)) ?? string.Empty;
        var q = string.Join(" ", terms);
        if (primary.Equals(q, StringComparison.OrdinalIgnoreCase)) score -= 30;
        else if (primary.StartsWith(q, StringComparison.OrdinalIgnoreCase)) score -= 10;
        return score;
    }

    private static List<GlobalSearchHit> Order(List<GlobalSearchHit> hits)
        => hits
            .OrderBy(h => h.Score)
            .ThenBy(h => h.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(h => h.Subtitle, StringComparer.OrdinalIgnoreCase)
            .ThenBy(h => h.Key, StringComparer.Ordinal)
            .ToList();
}
