using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public sealed record SheetCursor(CellAddress Active, CellRange Selection, CellAddress TopLeft)
{
    public static readonly SheetCursor Origin = new(CellAddress.First, CellRange.Single(CellAddress.First), CellAddress.First);

    public bool IsOrigin => this == Origin;
}
