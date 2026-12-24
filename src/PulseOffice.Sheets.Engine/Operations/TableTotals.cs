using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public interface ITableTotals
{
    DatabaseRange? Add(CalculationEngine engine, DatabaseRange table, string label);

    DatabaseRange Remove(CalculationEngine engine, DatabaseRange table);
}

public sealed class TableTotals : ITableTotals
{
    private const int SumOfVisible = 109;

    public DatabaseRange? Add(CalculationEngine engine, DatabaseRange table, string label)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(table);
        if (table.HasTotalsRow) return table;
        var row = table.Range.End.Row + 1;
        if (row >= CellAddress.MaxRows) return null;
        var sheet = engine.Workbook.Sheets[table.SheetIndex];
        var cells = Enumerable.Range(table.Range.Start.Column, table.Range.ColumnCount).Select(column => new CellAddress(row, column)).ToList();
        if (cells.Any(address => sheet[address] is var cell && (cell.HasFormula || !cell.Value.IsEmpty))) return null;
        if (engine.Workbook.DatabaseRanges.All.Any(other => other.SheetIndex == table.SheetIndex && other.Name != table.Name
                && other.Range.IntersectsWith(new CellRange(cells[0], cells[^1])))) return null;

        var first = table.FirstBodyRow;
        var last = table.Range.End.Row;
        var totalled = table with
        {
            Range = new CellRange(table.Range.Start, new CellAddress(row, table.Range.End.Column)),
            HasTotalsRow = true,
            Banding = (table.Banding ?? PulseOffice.Document.Tables.TableBanding.Standard) with { LastRow = true },
        };
        engine.Batch(() =>
        {
            foreach (var address in cells)
            {
                var target = new SheetCell(table.SheetIndex, address);
                if (address.Column == table.Range.Start.Column) engine.SetValue(target, CellValue.Text(label));
                else if (last >= first && Numeric(engine, table.SheetIndex, address.Column, first, last))
                    engine.SetFormula(target, $"=SUBTOTAL({SumOfVisible};{new CellRange(new CellAddress(first, address.Column), new CellAddress(last, address.Column))})");
                var above = new CellAddress(last, address.Column);
                if (sheet.OwnStyleAt(above) is { } style) sheet.SetStyle(address, style);
            }
            engine.Workbook.DatabaseRanges.Define(totalled);
        });
        return totalled;
    }

    public DatabaseRange Remove(CalculationEngine engine, DatabaseRange table)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(table);
        if (!table.HasTotalsRow || table.Range.RowCount < 2) return table;
        var row = table.Range.End.Row;
        var plain = table with
        {
            Range = new CellRange(table.Range.Start, new CellAddress(row - 1, table.Range.End.Column)),
            HasTotalsRow = false,
            Banding = table.Banding is { } banding ? banding with { LastRow = false } : null,
        };
        engine.Batch(() =>
        {
            for (var column = table.Range.Start.Column; column <= table.Range.End.Column; column++)
                engine.SetValue(new SheetCell(table.SheetIndex, new CellAddress(row, column)), CellValue.Empty);
            engine.Workbook.DatabaseRanges.Define(plain);
        });
        return plain;
    }

    private bool Numeric(CalculationEngine engine, int sheetIndex, int column, int first, int last) =>
        Enumerable.Range(first, last - first + 1).Any(row => engine.GetValue(new SheetCell(sheetIndex, new CellAddress(row, column))).Kind == ValueKind.Number);
}
