using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public static class FillReach
{
    public static CellRange? Toward(CellRange source, CellAddress target)
    {
        if (target.Row > source.End.Row)
            return new CellRange(source.Start, new CellAddress(target.Row, source.End.Column));
        if (target.Row < source.Start.Row)
            return new CellRange(new CellAddress(target.Row, source.Start.Column), source.End);
        if (target.Column > source.End.Column)
            return new CellRange(source.Start, new CellAddress(source.End.Row, target.Column));
        if (target.Column < source.Start.Column)
            return new CellRange(new CellAddress(source.Start.Row, target.Column), source.End);
        return null;
    }
}
