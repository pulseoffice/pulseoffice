using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public interface ITableResize
{
    DatabaseRange? GrownBy(Workbook workbook, int sheetIndex, CellAddress typed);

    string? Refusal(Workbook workbook, DatabaseRange table, CellRange range);

    void Resize(CalculationEngine engine, DatabaseRange table, CellRange range, Func<int, string> columnName);

    DatabaseRange? CalculatedBy(Workbook workbook, int sheetIndex, CellAddress typed);

    void FillCalculatedColumn(CalculationEngine engine, DatabaseRange table, int columnOffset);
}

public sealed class TableResize : ITableResize
{
    private readonly FormulaTranslator _translator = new();

    public DatabaseRange? GrownBy(Workbook workbook, int sheetIndex, CellAddress typed)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        foreach (var table in workbook.DatabaseRanges.All.Where(table => table.SheetIndex == sheetIndex && table.QueryBindingId is null))
        {
            var range = table.Range;
            CellRange? grown = null;
            if (!table.HasTotalsRow && typed.Row == range.End.Row + 1 && typed.Column >= range.Start.Column && typed.Column <= range.End.Column)
                grown = new CellRange(range.Start, new CellAddress(typed.Row, range.End.Column));
            else if (typed.Column == range.End.Column + 1 && typed.Row >= range.Start.Row && typed.Row <= range.End.Row)
                grown = new CellRange(range.Start, new CellAddress(range.End.Row, typed.Column));
            if (grown is { } candidate && Refusal(workbook, table, candidate) is null) return table with { Range = candidate };
        }
        return null;
    }

    public string? Refusal(Workbook workbook, DatabaseRange table, CellRange range)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(table);
        if (table.SheetIndex < 0 || table.SheetIndex >= workbook.Sheets.Count) return "sheet";
        if (range.Start.Row != table.Range.Start.Row || !range.IntersectsWith(table.Range)) return "header";
        if (range.RowCount < (table.HasHeader ? 2 : 1) + (table.HasTotalsRow ? 1 : 0)) return "size";
        var sheet = workbook.Sheets[table.SheetIndex];
        if (workbook.DatabaseRanges.All.Any(other => other.SheetIndex == table.SheetIndex
                && !string.Equals(other.Name, table.Name, StringComparison.OrdinalIgnoreCase) && other.Range.IntersectsWith(range))) return "overlap";
        if (sheet.Merges.Overlapping(range).Any(merge => !table.Range.Contains(merge.Start) || !table.Range.Contains(merge.End))) return "merge";
        if (sheet.QueryBindings.All.Any(binding => binding.Range.IntersectsWith(range))) return "query";
        return null;
    }

    public void Resize(CalculationEngine engine, DatabaseRange table, CellRange range, Func<int, string> columnName)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(columnName);
        var workbook = engine.Workbook;
        var sheet = workbook.Sheets[table.SheetIndex];
        var old = table.Range;
        var firstBody = old.Start.Row + (table.HasHeader ? 1 : 0);
        var lastBody = old.End.Row - (table.HasTotalsRow ? 1 : 0);

        engine.Batch(() =>
        {
            for (var row = range.Start.Row; row <= range.End.Row; row++)
                for (var column = range.Start.Column; column <= range.End.Column; column++)
                {
                    var address = new CellAddress(row, column);
                    if (old.Contains(address)) continue;
                    var model = new CellAddress(
                        row > old.End.Row ? Pattern(row, firstBody, lastBody) : row,
                        column > old.End.Column ? Pattern(column, old.Start.Column, old.End.Column) : column);
                    if (old.Contains(model) && sheet.OwnStyleAt(model) is { } style) sheet.SetStyle(address, style);
                    if (row > old.End.Row && column <= old.End.Column) FillCalculated(engine, table, sheet, address, lastBody, firstBody);
                }

            if (table.HasHeader)
                for (var column = old.End.Column + 1; column <= range.End.Column; column++)
                {
                    var header = new CellAddress(range.Start.Row, column);
                    if (sheet[header] is { HasFormula: false } cell && cell.Value.IsEmpty)
                        engine.SetValue(new SheetCell(table.SheetIndex, header), CellValue.Text(columnName(column - range.Start.Column + 1)));
                }

            if (sheet.AutoFilter.Range is { } filtered && filtered == old) sheet.AutoFilter.Activate(range, table.HasHeader);
            workbook.DatabaseRanges.Define(table with { Range = range });
        });
    }

    private int Pattern(int index, int first, int last)
    {
        if (last < first) return last;
        var model = index - 2;
        while (model > last) model -= 2;
        return model >= first ? model : last;
    }

    public DatabaseRange? CalculatedBy(Workbook workbook, int sheetIndex, CellAddress typed)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count) return null;
        var sheet = workbook.Sheets[sheetIndex];
        if (sheet[typed].Formula is not { } formula) return null;
        foreach (var table in workbook.DatabaseRanges.All.Where(table => table.SheetIndex == sheetIndex && table.QueryBindingId is null))
        {
            if (typed.Row < table.FirstBodyRow || typed.Row > table.LastBodyRow || typed.Column < table.Range.Start.Column || typed.Column > table.Range.End.Column) continue;
            if (table.LastBodyRow <= table.FirstBodyRow) return null;
            var offset = typed.Column - table.Range.Start.Column;
            if (_translator.Translate(formula, table.FirstBodyRow - typed.Row, 0) is not { } first) return null;
            var current = table.CalculatedFormula(offset);
            if (string.Equals(current, first, StringComparison.Ordinal)) return null;
            var others = Enumerable.Range(table.FirstBodyRow, table.LastBodyRow - table.FirstBodyRow + 1).Where(row => row != typed.Row)
                .Select(row => (Row: row, Cell: sheet[new CellAddress(row, typed.Column)]));
            var takesOver = others.All(other => other.Cell is { HasFormula: false } plain && plain.Value.IsEmpty
                || current is not null && other.Cell.Formula is { } held && _translator.Translate(current, other.Row - table.FirstBodyRow, 0) == held);
            return takesOver ? table.WithCalculated(offset, first) : null;
        }
        return null;
    }

    public void FillCalculatedColumn(CalculationEngine engine, DatabaseRange table, int columnOffset)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(table);
        if (table.CalculatedFormula(columnOffset) is not { } formula) return;
        var column = table.Range.Start.Column + columnOffset;
        engine.Batch(() =>
        {
            for (var row = table.FirstBodyRow; row <= table.LastBodyRow; row++)
                if (_translator.Translate(formula, row - table.FirstBodyRow, 0) is { } shifted && engine.Workbook.Sheets[table.SheetIndex][new CellAddress(row, column)].Formula != shifted)
                    engine.SetFormula(new SheetCell(table.SheetIndex, new CellAddress(row, column)), shifted);
            engine.Workbook.DatabaseRanges.Define(table);
        });
    }

    private void FillCalculated(CalculationEngine engine, DatabaseRange table, Worksheet sheet, CellAddress address, int lastBody, int firstBody)
    {
        var sheetIndex = table.SheetIndex;
        if (sheet[address] is not { HasFormula: false } target || !target.Value.IsEmpty) return;
        if (table.CalculatedFormula(address.Column - table.Range.Start.Column) is { } calculated)
        {
            if (_translator.Translate(calculated, address.Row - firstBody, 0) is { } placed) engine.SetFormula(new SheetCell(sheetIndex, address), placed);
            return;
        }
        if (lastBody - 1 < firstBody) return;
        var last = sheet[new CellAddress(lastBody, address.Column)].Formula;
        var before = sheet[new CellAddress(lastBody - 1, address.Column)].Formula;
        if (last is null || before is null || _translator.Translate(before, 2, 0) is not { } expected || expected != _translator.Translate(last, 1, 0)) return;
        if (_translator.Translate(last, address.Row - lastBody, 0) is { } shifted) engine.SetFormula(new SheetCell(sheetIndex, address), shifted);
    }
}
