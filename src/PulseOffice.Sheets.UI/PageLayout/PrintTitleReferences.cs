using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Sheets.UI.PageLayout;

public interface IPrintTitleReferences
{
    string Text(PrintTitleBand band, StructureAxis axis);

    PrintTitleBand? Read(string text, StructureAxis axis);

    PrintTitleBand Of(CellRange range, StructureAxis axis);
}

public sealed class PrintTitleReferences : IPrintTitleReferences
{
    public string Text(PrintTitleBand band, StructureAxis axis) =>
        band.IsEmpty ? string.Empty : $"{Index(band.Start, axis)}:{Index(band.End, axis)}";

    public PrintTitleBand? Read(string text, StructureAxis axis)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0) return new PrintTitleBand(0, 0);

        var parts = trimmed.Split(':');
        if (parts.Length > 2) return null;
        var first = Parse(parts[0], axis);
        var last = parts.Length == 2 ? Parse(parts[1], axis) : first;
        if (first is not { } start || last is not { } end) return null;
        return new PrintTitleBand(Math.Min(start, end), Math.Abs(end - start) + 1);
    }

    public PrintTitleBand Of(CellRange range, StructureAxis axis) => axis == StructureAxis.Rows
        ? new PrintTitleBand(range.Start.Row, range.RowCount)
        : new PrintTitleBand(range.Start.Column, range.ColumnCount);

    private string Index(int index, StructureAxis axis) => "$" + (axis == StructureAxis.Rows
        ? (index + 1).ToString(CultureInfo.InvariantCulture)
        : CellAddress.ColumnName(index));

    private int? Parse(string part, StructureAxis axis)
    {
        var clean = part.Trim().TrimStart('$');
        if (axis == StructureAxis.Columns)
            return CellAddress.ParseColumn(clean) is var column and >= 0 && column < CellAddress.MaxColumns ? column : null;
        return int.TryParse(clean, NumberStyles.None, CultureInfo.InvariantCulture, out var row) && row >= 1 && row <= CellAddress.MaxRows
            ? row - 1
            : null;
    }
}
