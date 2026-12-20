using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

public sealed record SelectionTotals(int Filled, int Numbers, double Sum)
{
    public double Minimum { get; init; }

    public double Maximum { get; init; }

    public double Average => Numbers == 0 ? 0 : Sum / Numbers;
}

public interface ISelectionSummary
{
    SelectionTotals Summarize(Worksheet sheet, CellRange range);
}

public sealed class SelectionSummary : ISelectionSummary
{
    public SelectionTotals Summarize(Worksheet sheet, CellRange range)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var filled = 0;
        var numbers = 0;
        var sum = 0d;
        var minimum = double.PositiveInfinity;
        var maximum = double.NegativeInfinity;

        foreach (var (address, cell) in sheet.NonEmptyCellsIn(range))
        {
            if (cell.Value.IsEmpty || sheet.Layout.IsRowHidden(address.Row) || sheet.Layout.IsColumnHidden(address.Column)) continue;

            filled++;
            if (cell.Value.Kind != ValueKind.Number) continue;

            numbers++;
            var number = cell.Value.AsNumber();
            sum += number;
            minimum = Math.Min(minimum, number);
            maximum = Math.Max(maximum, number);
        }

        return new SelectionTotals(filled, numbers, sum)
        {
            Minimum = numbers == 0 ? 0 : minimum,
            Maximum = numbers == 0 ? 0 : maximum,
        };
    }
}
