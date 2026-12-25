using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Recalculation;

internal sealed class DisplayedPrecision
{
    private const int DeepestDecimals = 15;

    public CellValue Of(Workbook workbook, Worksheet sheet, CellAddress address, CellValue value)
    {
        if (!workbook.Calculation.PrecisionAsShown || value.Kind != ValueKind.Number) return value;
        var format = workbook.NumberFormats.Get(workbook.Styles.Get(sheet.StyleIdAt(address)).NumberFormatId);
        if (format.IsGeneral || Section(format, value.AsNumber()) is not { ValueKind: FormatValueKind.Number, ShowsGeneral: false } section) return value;
        return CellValue.Number(Rounded(value.AsNumber(), section));
    }

    private FormatSection? Section(NumberFormat format, double number) =>
        format.Sections.FirstOrDefault(section => section.Condition?.Matches(number) == true)
        ?? (number < 0 && format.Sections.Count > 1 ? format.Sections[1]
            : number == 0 && format.Sections.Count > 2 ? format.Sections[2]
            : format.Sections.Count > 0 ? format.Sections[0] : null);

    private double Rounded(double number, FormatSection section)
    {
        var decimals = section.DecimalPlaces + (section.IsPercentage ? 2 : 0) - 3 * section.ThousandScale;
        if (decimals > DeepestDecimals) return number;
        if (decimals >= 0) return Math.Round(number, decimals, MidpointRounding.AwayFromZero);
        var scale = Math.Pow(10, -decimals);
        return Math.Round(number / scale, MidpointRounding.AwayFromZero) * scale;
    }
}
