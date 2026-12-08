namespace PulseOffice.Printing;

public sealed record PrintContent(int Layout, bool Comments, bool IncludeHidden);

public sealed record PrintProfile(string LayoutLabel, IReadOnlyList<string> Layouts)
{
    public int InitialLayout { get; init; }

    public string? IncludeHiddenLabel { get; init; }
}
