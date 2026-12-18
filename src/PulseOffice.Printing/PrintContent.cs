namespace PulseOffice.Printing;

public sealed record PrintScaling(double Scale, int? PagesWide, int? PagesTall)
{
    public bool Fits => PagesWide is not null || PagesTall is not null;
}

public sealed record PrintContent(int Layout, bool Comments, bool IncludeHidden)
{
    public PrintScaling? Scaling { get; init; }

    public bool? Markup { get; init; }
}

public sealed record PrintProfile(string LayoutLabel, IReadOnlyList<string> Layouts)
{
    public int InitialLayout { get; init; }

    public string? IncludeHiddenLabel { get; init; }

    public PrintScaling? InitialScaling { get; init; }
}
