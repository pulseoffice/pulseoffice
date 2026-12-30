using PulseOffice.Foundation.Units;

namespace PulseOffice.Sheets.Printing;

public readonly record struct SheetPageDirection(bool RightToLeft, DocumentRect Page)
{
    public DocumentRect Placed(DocumentRect area) =>
        RightToLeft ? area with { Left = Page.Left + Page.Right - area.Right } : area;

    public DocumentPoint Placed(DocumentPoint point) =>
        RightToLeft ? new DocumentPoint(Page.Left + Page.Right - point.X, point.Y) : point;
}
