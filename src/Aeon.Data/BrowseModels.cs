namespace Aeon.Data;

/// <summary>Flat, plain display records mirroring the browse steps. No persistence,
/// no behaviour - the source of truth stays the Aeon.Data bundle models.</summary>
public sealed record SportRow(string Name, int PrimaryCount, int AlsoCount = 0)
{
    public int ComplexCount => PrimaryCount + AlsoCount;
    public string CountLabel => AlsoCount > 0
        ? $"{PrimaryCount} + {AlsoCount} also"
        : $"{PrimaryCount} complexes";
}

public sealed record RoleRow(string Role, int PrimaryCount, int AlsoCount = 0)
{
    public int ComplexCount => PrimaryCount + AlsoCount;
    public string CountLabel => AlsoCount > 0
        ? $"{PrimaryCount} + {AlsoCount} also"
        : $"{PrimaryCount} complexes";
}

public sealed record CategoryRow(string Category, int PrimaryCount, int AlsoCount = 0)
{
    public int ComplexCount => PrimaryCount + AlsoCount;
    public string CountLabel => AlsoCount > 0
        ? $"{PrimaryCount} + {AlsoCount} also"
        : $"{PrimaryCount} complexes";
}

public sealed record IdeaRow(Complex Complex, bool IsAlsoSuit = false, string? AlsoSuitsNote = null, bool IsPinned = false)
{
    public bool HasGoals => Complex.Goals is { Count: > 0 };
    public string GoalsPreview => HasGoals ? string.Join(" · ", Complex.Goals!) : string.Empty;
    public bool ShowAlsoSuits => IsAlsoSuit && !string.IsNullOrWhiteSpace(AlsoSuitsNote);
}
