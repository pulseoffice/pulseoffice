using PulseOffice.Document.Slicers;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Pivot.Slicers;

public sealed record SlicerTable(DatabaseRange Definition, Worksheet Sheet, CellRange Range, int Column, bool UsesSheetFilter, IReadOnlyList<ColumnFilter> Filters)
{
    public PivotDefinition AsSource() => new()
    {
        Id = Definition.Name,
        Name = Definition.Name,
        SourceSheet = Sheet.Name,
        SourceRange = Range,
        DestinationSheet = Sheet.Name,
        Destination = Range.Start,
    };
}

public interface ISlicerTables
{
    SlicerTable? Find(Workbook workbook, SlicerTarget target);

    void Filter(Workbook workbook, SlicerTable table, ColumnFilter filter);
}

public sealed class SlicerTables : ISlicerTables
{
    public SlicerTable? Find(Workbook workbook, SlicerTarget target)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(target);
        if (target.TableName is not { } name || workbook.DatabaseRanges.Find(name) is not { HasHeader: true } definition
            || definition.SheetIndex < 0 || definition.SheetIndex >= workbook.Sheets.Count) return null;

        var sheet = workbook.Sheets[definition.SheetIndex];
        var range = definition.RangeWithoutTotals;
        for (var column = 0; column < range.ColumnCount; column++)
        {
            if (!string.Equals(sheet.GetValue(new CellAddress(range.Start.Row, range.Start.Column + column)).ToString(), target.FieldName, StringComparison.Ordinal)) continue;
            var own = sheet.AutoFilter.Range is { } filtered && (filtered == range || filtered == definition.Range);
            return new SlicerTable(definition, sheet, range, column, own, own ? sheet.AutoFilter.Filters : definition.Filters);
        }
        return null;
    }

    public void Filter(Workbook workbook, SlicerTable table, ColumnFilter filter)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(filter);
        if (table.UsesSheetFilter)
        {
            table.Sheet.AutoFilter.Set(filter);
            return;
        }

        var others = table.Definition.Filters.Where(known => known.ColumnOffset != filter.ColumnOffset);
        workbook.DatabaseRanges.Define(table.Definition with { Filters = filter.IsEmpty ? [.. others] : [.. others, filter] });
    }
}
