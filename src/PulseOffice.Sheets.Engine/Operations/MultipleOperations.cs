using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record MultipleOperationsRequest
{
    public required CellRange Target { get; init; }

    public required IReadOnlyList<SheetCell> Formulas { get; init; }

    public SheetCell? RowInput { get; init; }

    public SheetCell? ColumnInput { get; init; }

    public bool IsValid => Formulas.Count > 0 && (RowInput is not null || ColumnInput is not null);
}

public sealed record MultipleOperationsResult(IReadOnlyDictionary<CellAddress, CellValue> Values);

public interface IMultipleOperations
{
    MultipleOperationsResult Compute(CalculationEngine engine, int sheetIndex, MultipleOperationsRequest request);

    IReadOnlyDictionary<CellAddress, string> Formulas(Worksheet sheet, MultipleOperationsRequest request);
}

public sealed class MultipleOperations : IMultipleOperations
{
    public MultipleOperationsResult Compute(
        CalculationEngine engine, int sheetIndex, MultipleOperationsRequest request)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(request);

        var values = new Dictionary<CellAddress, CellValue>();
        if (!request.IsValid) return new MultipleOperationsResult(values);

        var sheet = engine.Workbook.Sheets[sheetIndex];
        var target = request.Target;

        var rowInputOriginal = Save(engine, request.RowInput);
        var columnInputOriginal = Save(engine, request.ColumnInput);

        try
        {
            if (request.RowInput is not null && request.ColumnInput is not null)
                Cross(engine, sheet, request, values);
            else
                Single(engine, sheet, request, values);
        }
        finally
        {
            Restore(engine, request.RowInput, rowInputOriginal);
            Restore(engine, request.ColumnInput, columnInputOriginal);
        }

        return new MultipleOperationsResult(values);
    }

    private void Single(
        CalculationEngine engine, Worksheet sheet,
        MultipleOperationsRequest request, Dictionary<CellAddress, CellValue> values)
    {
        var target = request.Target;
        var byColumn = request.ColumnInput is not null;
        var input = request.ColumnInput ?? request.RowInput!;

        if (byColumn)
        {
            for (var row = target.Start.Row; row <= target.End.Row; row++)
            {
                var source = sheet.GetValue(new CellAddress(row, target.Start.Column));
                if (source.IsEmpty) continue;

                engine.SetValue(input.Value, source);

                for (var index = 0; index < request.Formulas.Count; index++)
                {
                    var column = target.Start.Column + 1 + index;
                    if (column > target.End.Column) break;

                    values[new CellAddress(row, column)] = engine.GetValue(request.Formulas[index]);
                }
            }

            return;
        }

        for (var column = target.Start.Column; column <= target.End.Column; column++)
        {
            var source = sheet.GetValue(new CellAddress(target.Start.Row, column));
            if (source.IsEmpty) continue;

            engine.SetValue(input.Value, source);

            for (var index = 0; index < request.Formulas.Count; index++)
            {
                var row = target.Start.Row + 1 + index;
                if (row > target.End.Row) break;

                values[new CellAddress(row, column)] = engine.GetValue(request.Formulas[index]);
            }
        }
    }

    private void Cross(
        CalculationEngine engine, Worksheet sheet,
        MultipleOperationsRequest request, Dictionary<CellAddress, CellValue> values)
    {
        var target = request.Target;
        var formula = request.Formulas[0];

        for (var row = target.Start.Row + 1; row <= target.End.Row; row++)
        {
            var rowValue = sheet.GetValue(new CellAddress(row, target.Start.Column));
            if (rowValue.IsEmpty) continue;

            engine.SetValue(request.ColumnInput!.Value, rowValue);

            for (var column = target.Start.Column + 1; column <= target.End.Column; column++)
            {
                var columnValue = sheet.GetValue(new CellAddress(target.Start.Row, column));
                if (columnValue.IsEmpty) continue;

                engine.SetValue(request.RowInput!.Value, columnValue);
                values[new CellAddress(row, column)] = engine.GetValue(formula);
            }
        }
    }

    public IReadOnlyDictionary<CellAddress, string> Formulas(Worksheet sheet, MultipleOperationsRequest request)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(request);
        var formulas = new Dictionary<CellAddress, string>();
        if (!request.IsValid) return formulas;
        var target = request.Target;
        var corner = target.Start;

        if (request.RowInput is { } rowInput && request.ColumnInput is { } columnInput)
        {
            var formula = Absolute(request.Formulas[0].Address);
            for (var row = corner.Row + 1; row <= target.End.Row; row++)
                for (var column = corner.Column + 1; column <= target.End.Column; column++)
                    if (!sheet.GetValue(new CellAddress(row, corner.Column)).IsEmpty && !sheet.GetValue(new CellAddress(corner.Row, column)).IsEmpty)
                        formulas[new CellAddress(row, column)] =
                            $"=MULTIPLE.OPERATIONS({formula};{Absolute(columnInput.Address)};{LeftHeader(corner, row)};{Absolute(rowInput.Address)};{TopHeader(corner, column)})";
            return formulas;
        }

        var input = Absolute((request.ColumnInput ?? request.RowInput!).Value.Address);
        var byColumn = request.ColumnInput is not null;
        for (var index = 0; index < request.Formulas.Count; index++)
        {
            var formula = Absolute(request.Formulas[index].Address);
            if (byColumn)
            {
                var column = corner.Column + 1 + index;
                if (column > target.End.Column) break;
                for (var row = corner.Row; row <= target.End.Row; row++)
                    if (!sheet.GetValue(new CellAddress(row, corner.Column)).IsEmpty)
                        formulas[new CellAddress(row, column)] = $"=MULTIPLE.OPERATIONS({formula};{input};{LeftHeader(corner, row)})";
            }
            else
            {
                var row = corner.Row + 1 + index;
                if (row > target.End.Row) break;
                for (var column = corner.Column; column <= target.End.Column; column++)
                    if (!sheet.GetValue(new CellAddress(corner.Row, column)).IsEmpty)
                        formulas[new CellAddress(row, column)] = $"=MULTIPLE.OPERATIONS({formula};{input};{TopHeader(corner, column)})";
            }
        }

        return formulas;
    }

    private string Absolute(CellAddress address) => address.ToA1(true, true);

    private string LeftHeader(CellAddress corner, int row) => new CellAddress(row, corner.Column).ToA1(true, false);

    private string TopHeader(CellAddress corner, int column) => new CellAddress(corner.Row, column).ToA1(false, true);

    private Cell? Save(CalculationEngine engine, SheetCell? cell) =>
        cell is null ? null : engine.Workbook.Sheets[cell.Value.SheetIndex][cell.Value.Address];

    private void Restore(CalculationEngine engine, SheetCell? cell, Cell? original)
    {
        if (cell is null || original is null) return;

        if (original.HasFormula) engine.SetFormula(cell.Value, original.Formula!);
        else engine.SetValue(cell.Value, original.Value);
    }
}
