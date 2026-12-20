namespace Aeon.Data;

public sealed class ProgramGroup : IReadOnlyList<ProgramRow>
{
    public ProgramGroup(string header, IReadOnlyList<ProgramRow> items, bool isExpanded = true)
    {
        Header = header;
        AllItems = items;
        IsExpanded = isExpanded;
    }

    public string Header { get; }
    public IReadOnlyList<ProgramRow> AllItems { get; }
    public bool IsExpanded { get; set; }
    public string DisplayHeader => GroupCollapse.DisplayHeader(Header, AllItems.Count);
    public string Chevron => GroupCollapse.Chevron(IsExpanded);
    public IReadOnlyList<ProgramRow> Items => IsExpanded ? AllItems : Array.Empty<ProgramRow>();

    public ProgramRow this[int index] => Items[index];
    public int Count => Items.Count;
    public IEnumerator<ProgramRow> GetEnumerator() => Items.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
