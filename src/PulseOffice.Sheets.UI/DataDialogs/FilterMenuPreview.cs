using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Sheets.UI.DataDialogs;

public interface IFilterMenuPreviews
{
    IFilterMenuPreview For(Worksheet sheet, CellRange range, int columnOffset, bool hasHeader, Styling.StyleCatalog? styles);
}

public interface IFilterMenuPreview
{
    int ShownRows(ColumnFilter candidate);

    IReadOnlySet<string>? PassingValues(ColumnFilter? current);
}

public sealed class FilterMenuPreviews(ISheetFilter filter) : IFilterMenuPreviews
{
    public FilterMenuPreviews() : this(new SheetFilterService())
    {
    }

    public IFilterMenuPreview For(Worksheet sheet, CellRange range, int columnOffset, bool hasHeader, Styling.StyleCatalog? styles) =>
        new FilterMenuPreview(filter, sheet, range, columnOffset, hasHeader, styles);
}

public sealed class FilterMenuPreview(
    ISheetFilter filter, Worksheet sheet, CellRange range, int columnOffset, bool hasHeader, Styling.StyleCatalog? styles) : IFilterMenuPreview
{
    private int FirstRow => range.Start.Row + (hasHeader ? 1 : 0);

    public int ShownRows(ColumnFilter candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        IReadOnlyList<ColumnFilter> filters = [.. sheet.AutoFilter.Filters.Where(other => other.ColumnOffset != columnOffset),
            .. candidate.IsEmpty ? [] : new[] { candidate with { ColumnOffset = columnOffset } }];
        var rows = Math.Max(0, range.End.Row - FirstRow + 1);
        return rows - filter.RowsToHide(sheet, range, filters, hasHeader, styles).Count;
    }

    public IReadOnlySet<string>? PassingValues(ColumnFilter? current)
    {
        if (current is null) return null;
        var conditions = current with { AllowedValues = null, IncludeBlanks = true };
        if (conditions.IsEmpty) return null;
        var hidden = filter.RowsToHide(sheet, range, [conditions], hasHeader, styles);
        var column = range.Start.Column + columnOffset;
        return Enumerable.Range(FirstRow, Math.Max(0, range.End.Row - FirstRow + 1))
            .Where(row => !hidden.Contains(row))
            .Select(row => sheet[new CellAddress(row, column)].Value)
            .Where(value => !value.IsEmpty)
            .Select(value => value.ToString())
            .ToHashSet(StringComparer.CurrentCultureIgnoreCase);
    }
}
