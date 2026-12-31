using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public sealed record SheetCursor(CellAddress Active, CellRange Selection, CellAddress TopLeft)
{
    public static readonly SheetCursor Origin = new(CellAddress.First, CellRange.Single(CellAddress.First), CellAddress.First);

    public IReadOnlyList<CellRange> Others { get; init; } = [];

    public IReadOnlyList<CellRange> Areas => [.. Others, Selection];

    public bool IsOrigin => Others.Count == 0 && Active == Origin.Active && Selection == Origin.Selection && TopLeft == Origin.TopLeft;
}
