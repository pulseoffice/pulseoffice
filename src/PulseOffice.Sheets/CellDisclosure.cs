using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets;

public interface ICellDisclosure
{
    Cell Disclosed(Worksheet sheet, CellAddress address);
}

public sealed class CellDisclosure : ICellDisclosure
{
    public Cell Disclosed(Worksheet sheet, CellAddress address)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var cell = sheet[address];
        if (!sheet.Protection.IsEnabled || sheet.Owner?.Styles is not { } styles) return cell;
        if (sheet.Protection.HidesContentOf(StyleOf(sheet, styles, address)))
            return WithoutFormula(cell) with { Value = CellValue.Empty, Hyperlink = null, HyperlinkTip = null };
        return sheet.Protection.HidesFormulaOf(StyleOf(sheet, styles, sheet.FormulaHolder(address))) ? WithoutFormula(cell) : cell;
    }

    private CellStyle StyleOf(Worksheet sheet, StyleCatalog styles, CellAddress address) => styles.Get(sheet.StyleIdAt(address));

    private Cell WithoutFormula(Cell cell) => cell with
    {
        Formula = null,
        ArrayFormulaRange = null,
        IsArrayAnchor = false,
        SpillRange = null,
        IsSpilled = false,
        ImplicitIntersection = false,
        UsesArrays = false,
        InferredFormatId = 0,
    };
}
