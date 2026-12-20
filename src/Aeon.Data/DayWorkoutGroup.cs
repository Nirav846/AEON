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
