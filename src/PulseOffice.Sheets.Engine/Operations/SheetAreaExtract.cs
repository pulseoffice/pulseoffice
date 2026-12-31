using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record ExtractedAreas(Workbook Workbook, Worksheet Sheet, CellRange Range);

public interface ISheetAreaExtract
{
    ExtractedAreas Extract(Workbook workbook, Worksheet sheet, AlignedAreas areas);
}

public sealed class SheetAreaExtract(ISheetClipboard clipboard) : ISheetAreaExtract
{
    private const PasteParts Kept = PasteParts.Values | PasteParts.Styles | PasteParts.Comments | PasteParts.Validation;

    public ExtractedAreas Extract(Workbook workbook, Worksheet sheet, AlignedAreas areas)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(areas);

        var extracted = new Workbook();
        workbook.Styles.CopyTo(extracted.Styles);
        workbook.NumberFormats.CopyTo(extracted.NumberFormats);
        var target = extracted.AddSheet(sheet.Name);
        target.RightToLeft = sheet.RightToLeft;

        foreach (var (area, offset) in areas.Placed())
        {
            clipboard.Paste(clipboard.Copy(sheet, area), target, offset, area.Start, new PasteRequest { Parts = Kept });
            CopySizes(sheet.Layout, target.Layout, area, offset);
        }

        return new ExtractedAreas(extracted, target, new CellRange(CellAddress.First, new CellAddress(areas.RowCount - 1, areas.ColumnCount - 1)));
    }

    private void CopySizes(SheetLayout source, SheetLayout target, CellRange area, CellAddress offset)
    {
        foreach (var (column, width) in source.ColumnWidths.Where(entry => entry.Key >= area.Start.Column && entry.Key <= area.End.Column).ToList())
            target.SetColumnWidth(offset.Column + column - area.Start.Column, width);
        foreach (var (row, height) in source.RowHeights.Where(entry => entry.Key >= area.Start.Row && entry.Key <= area.End.Row).ToList())
            target.SetRowHeight(offset.Row + row - area.Start.Row, height);
    }
}
