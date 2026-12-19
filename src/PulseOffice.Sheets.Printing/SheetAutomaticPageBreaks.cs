using PulseOffice.Printing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Printing;

public sealed record SheetPageBreaks(IReadOnlySet<int> Rows, IReadOnlySet<int> Columns)
{
    public static SheetPageBreaks None { get; } = new(new HashSet<int>(), new HashSet<int>());
}

public interface ISheetAutomaticPageBreaks
{
    SheetPageBreaks Of(Workbook workbook, Worksheet sheet);
}

public sealed class SheetAutomaticPageBreaks(ISheetPrintOptionsFactory options, ICellPresenter presenter, IHeaderFooterFields fields) : ISheetAutomaticPageBreaks
{
    public SheetPageBreaks Of(Workbook workbook, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        var rows = new HashSet<int>();
        var columns = new HashSet<int>();
        foreach (var part in options.For(workbook, sheet, string.Empty))
        {
            var pages = new SheetPrintDocument(sheet, workbook.Styles, presenter, fields, part).Pages;
            rows.UnionWith(pages.Select(page => page.Rows.First).Distinct().Order().Skip(1));
            columns.UnionWith(pages.Select(page => page.Columns.First).Distinct().Order().Skip(1));
        }
        rows.ExceptWith(sheet.RowBreaks);
        columns.ExceptWith(sheet.ColumnBreaks);
        return new SheetPageBreaks(rows, columns);
    }
}
