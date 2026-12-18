namespace Aeon.Data;

/// <summary>
/// Pure read logic for the Care tab. Nothing here touches UI or storage.
/// Array order is authored coaching order: nothing in this file sorts a card's
/// mobility/stability/strength or keywords arrays.
/// </summary>
public static class CareResolver
{
    /// <summary>Area ids in their authored display order, with no card filtering.</summary>
    public static IReadOnlyList<CareBodyArea> Areas(Bundle? bundle)
        => bundle?.Care?.BodyAreas ?? new List<CareBodyArea>();

    /// <summary>Cards for an area, in authored display order. Empty for an empty area.</summary>
    public static IReadOnlyList<CareCard> CardsForArea(Bundle? bundle, string areaId)
        => (bundle?.Care?.Cards ?? new List<CareCard>())
           .Where(c => string.Equals(c.AreaId, areaId, StringComparison.Ordinal))
           .ToList();

    /// <summary>
    /// Search title, summary, keywords and the containing area name. Case-insensitive;
    /// blank search returns all cards. Results follow area then card display order.
    /// </summary>
    public static IReadOnlyList<CareCard> Search(Bundle? bundle, string? query)
    {
        var text = (query ?? string.Empty).Trim();
        var cards = bundle?.Care?.Cards ?? new List<CareCard>();
        if (text.Length == 0)
        {
            return cards;
        }

        var areaNames = (bundle?.Care?.BodyAreas ?? new List<CareBodyArea>())
            .ToDictionary(a => a.AreaId, a => a.Name, StringComparer.Ordinal);

        return cards.Where(c =>
        {
            if (Contains(c.Title, text) || Contains(c.Summary, text)) return true;
            if ((c.Keywords ?? new List<string>()).Any(k => Contains(k, text))) return true;
            return areaNames.TryGetValue(c.AreaId, out var area) && Contains(area, text);
        }).ToList();
    }

    /// <summary>
    /// No-equipment filter: only equipment == "no_equip" rows survive in
    /// stability and strength. Mobility always shows in full, in authored order,
    /// because every mobility row is doable without equipment.
    /// </summary>
    public static IReadOnlyList<CareItem> FilterItems(IReadOnlyList<CareItem>? items, bool noEquipOnly)
        => FilterItemsCore(items, noEquipOnly, isMobility: false);

    public static IReadOnlyList<CareItem> FilterItems(IReadOnlyList<CareItem>? items, bool noEquipOnly, bool isMobility)
        => FilterItemsCore(items, noEquipOnly, isMobility);

    private static IReadOnlyList<CareItem> FilterItemsCore(IReadOnlyList<CareItem>? items, bool noEquipOnly, bool isMobility)
    {
        var source = items ?? new List<CareItem>();
        if (!noEquipOnly || isMobility)
        {
            return source.ToList();
        }
        return source.Where(i => string.Equals(i.Equipment, "no_equip", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Resolve a linked complex through ComplexResolver and the V4 redirect table.
    /// Found=false means "no longer available" - the caller shows that phrase rather
    /// than a dead link or a null reference.
    /// </summary>
    public static CareComplexLookup LookupComplex(Bundle? bundle, int complexId)
    {
        if (bundle is null)
        {
            return new CareComplexLookup(false, "no longer available");
        }
        var (complex, _) = ComplexResolver.Resolve(
            bundle.Complexes ?? new List<Complex>(), bundle.ComplexRedirects, complexId);
        return complex is null
            ? new CareComplexLookup(false, "no longer available")
            : new CareComplexLookup(true, complex.Name);
    }

    private static bool Contains(string? value, string text)
        => value is not null && value.Contains(text, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Name comes from the current approved complex; Found=false carries the
/// graceful fallback text used by the UI and the clipboard formatter.</summary>
public sealed record CareComplexLookup(bool Found, string Name);
