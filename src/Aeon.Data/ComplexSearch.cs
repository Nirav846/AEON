using System;
using System.Collections.Generic;
using System.Linq;

namespace Aeon.Data;

public static class ComplexSearch
{
    /// <summary>Ordinal case-insensitive contains across the searchable text fields,
    /// reporting WHICH field matched so the coach can see why a result appeared.
    /// how_to_perform and manual text are deliberately NOT searched (long text gives noisy matches).</summary>
    public static string? MatchField(string term, Complex c)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;
        if (Contains(c.Name)) return "name";
        if (Contains(c.Focus)) return "focus";
        if (Contains(c.Category)) return "category";
        if (c.Goals is not null && c.Goals.Any(Contains)) return "goals";
        if (Contains(c.Muscles)) return "muscles";
        if (Contains(c.Execution)) return "execution";
        if (Contains(c.Swap)) return "swap";
        if (c.Equipment is not null && c.Equipment.Any(Contains)) return "equipment";
        return null;

        bool Contains(string? s) =>
            s is not null && s.Contains(term, StringComparison.OrdinalIgnoreCase);
    }
}
