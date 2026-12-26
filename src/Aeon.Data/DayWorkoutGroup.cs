namespace Aeon.Data;

public sealed class DayWorkoutGroup : IReadOnlyList<DayWorkoutRow>
{
    public DayWorkoutGroup(string header, IReadOnlyList<DayWorkoutRow> items, bool isExpanded = true)
    {
        Header = header;
        AllItems = items;
        IsExpanded = isExpanded;
    }

    public string Header { get; }

    /// <summary>Set when the list is filtered to this one group, so the filter
    /// button already names it.</summary>
    public bool IsOnlySelection { get; init; }

    /// <summary>A repeated heading is hidden, unless the group is collapsed and
    /// the heading is the only way to open it again.</summary>
    public bool ShowHeader => !IsOnlySelection || !IsExpanded;
    public IReadOnlyList<DayWorkoutRow> AllItems { get; }
    public bool IsExpanded { get; set; }
    public string DisplayHeader => GroupCollapse.DisplayHeader(Header, AllItems.Count);
    public string Chevron => GroupCollapse.Chevron(IsExpanded);
    public IReadOnlyList<DayWorkoutRow> Items => IsExpanded ? AllItems : Array.Empty<DayWorkoutRow>();

    public DayWorkoutRow this[int index] => Items[index];
    public int Count => Items.Count;
    public IEnumerator<DayWorkoutRow> GetEnumerator() => Items.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
