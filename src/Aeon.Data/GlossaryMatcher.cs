using System.Text.RegularExpressions;

namespace Aeon.Data;

/// <summary>Finds which glossary terms a screen's text mentions.</summary>
public static class GlossaryMatcher
{
    /// <summary>Matches whole words, ignoring case and hyphens, allowing a plural.
    /// Longer terms win, so "Short-Lever Copenhagen" does not also report
    /// "Copenhagen". Results follow the order of first mention.</summary>
    public static IReadOnlyList<GlossaryEntry> Find(IEnumerable<GlossaryEntry>? entries, IEnumerable<string?>? texts)
    {
        if (entries is null || texts is null) return Array.Empty<GlossaryEntry>();

        // A newline between texts stops a term being matched across two labels.
        var page = string.Join("\n", texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => Normalize(t!)));
        var taken = new bool[page.Length];
        var found = new Dictionary<GlossaryEntry, int>();

        var terms = entries
            .SelectMany(e => e.Aliases.Prepend(e.Name).Select(t => (Entry: e, Term: Normalize(t))))
            .Where(x => x.Term.Length > 0)
            .OrderByDescending(x => x.Term.Length);

        foreach (var (entry, term) in terms)
        {
            var pattern = $@"(?<![\w]){Regex.Escape(term).Replace("\\ ", " ")}(?:es|s)?(?![\w])";
            foreach (Match match in Regex.Matches(page, pattern))
            {
                if (Enumerable.Range(match.Index, match.Length).Any(i => taken[i])) continue;
                Array.Fill(taken, true, match.Index, match.Length);
                if (!found.TryGetValue(entry, out var first) || match.Index < first) found[entry] = match.Index;
            }
        }

        return found.OrderBy(p => p.Value).Select(p => p.Key).ToList();
    }

    private static string Normalize(string text)
        => Regex.Replace(text.ToLowerInvariant().Replace('-', ' ').Replace(",", ""), @"[ \t]+", " ").Trim();
}
