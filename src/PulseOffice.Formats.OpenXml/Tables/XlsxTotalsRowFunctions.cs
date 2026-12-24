using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxTotalsRowFunctions(ITableTotalFunctions functions)
{
    private readonly (int Subtotal, TotalsRowFunctionValues Function)[] _pairs =
    [
        (101, TotalsRowFunctionValues.Average), (102, TotalsRowFunctionValues.CountNumbers), (103, TotalsRowFunctionValues.Count),
        (104, TotalsRowFunctionValues.Maximum), (105, TotalsRowFunctionValues.Minimum), (107, TotalsRowFunctionValues.StandardDeviation),
        (109, TotalsRowFunctionValues.Sum), (110, TotalsRowFunctionValues.Variance),
    ];

    private readonly XlsxFormulaSyntax _formulas = new();

    public void Write(TableColumn column, DatabaseRange range, int offset, string name, string? formula, string? label)
    {
        if (formula is { Length: > 0 })
        {
            if (functions.SubtotalOf(formula, range, offset, name) is { } code && Function(code) is { } function) column.TotalsRowFunction = function;
            else
            {
                column.TotalsRowFunction = TotalsRowFunctionValues.Custom;
                column.TotalsRowFormula = new TotalsRowFormula(_formulas.ToOpenXml(formula));
            }
        }
        else if (label is { Length: > 0 }) column.TotalsRowLabel = label;
    }

    public void WriteHidden(TableColumn column, DatabaseRange range, int offset, string name)
    {
        if (range.HiddenTotals.FirstOrDefault(total => total.ColumnOffset == offset) is not { } total) return;
        if (total.Subtotal is { } code && Function(code) is { } function) column.TotalsRowFunction = function;
        else Write(column, range, offset, name, total.Formula, total.Label);
    }

    public TableTotal? Read(TableColumn column, int offset)
    {
        var function = column.TotalsRowFunction?.Value;
        if (function == TotalsRowFunctionValues.Custom && column.TotalsRowFormula?.Text is { Length: > 0 } formula)
            return new TableTotal(offset, Formula: _formulas.ToInternal(formula));
        if (function is { } chosen && _pairs.FirstOrDefault(pair => pair.Function == chosen) is { Subtotal: > 0 } pair)
            return new TableTotal(offset, Subtotal: pair.Subtotal);
        return column.TotalsRowLabel?.Value is { Length: > 0 } label ? new TableTotal(offset, Label: label) : null;
    }

    private TotalsRowFunctionValues? Function(int subtotal) =>
        _pairs.FirstOrDefault(pair => pair.Subtotal == subtotal) is { Subtotal: > 0 } pair ? pair.Function : null;
}
