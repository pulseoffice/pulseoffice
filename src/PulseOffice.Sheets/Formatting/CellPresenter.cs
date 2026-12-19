using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.Formatting;

public interface ICellPresenter
{
    FormattedCell Present(Cell cell, StyleCatalog styles, NumberFormatCatalog formats, double columnWidthInCharacters);
}

public sealed class CellPresenter(INumberFormatter formatter, IDateEpoch? epochs = null) : ICellPresenter
{
    public FormattedCell Present(Cell cell, StyleCatalog styles, NumberFormatCatalog formats, double columnWidthInCharacters)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentNullException.ThrowIfNull(styles);
        ArgumentNullException.ThrowIfNull(formats);

        var formatId = styles.Get(cell.StyleId).NumberFormatId;
        if (formatId == 0 && cell.HasFormula) formatId = cell.InferredFormatId;
        var format = formats.Get(formatId);
        using var entered = epochs is null || epochs.Current == formats.DateEpoch ? null : epochs.Enter(formats.DateEpoch);
        return formatter.Format(cell.Value, format, columnWidthInCharacters);
    }
}
