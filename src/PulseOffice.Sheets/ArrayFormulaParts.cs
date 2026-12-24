using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public interface IArrayFormulaParts
{
    bool Splits(Worksheet sheet, CellRange area);
}

public sealed class ArrayFormulaParts : IArrayFormulaParts
{
    public bool Splits(Worksheet sheet, CellRange area)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return sheet.NonEmptyCellsIn(area).Any(pair => pair.Value.ArrayFormulaRange is { } array
            && !(area.Contains(array.Start) && area.Contains(array.End)));
    }
}
