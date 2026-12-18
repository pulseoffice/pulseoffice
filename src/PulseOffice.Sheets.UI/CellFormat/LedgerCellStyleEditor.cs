using PulseOffice.Document.Borders;
using PulseOffice.Localization;
using PulseOffice.Sheets.Styling;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Sheets.UI.CellFormat;

public interface ILedgerCellStyleEditor
{
    Task<CellStyle?> EditAsync(Workbook workbook, NamedCellStyle named, string title, CancellationToken ct);
}

public sealed class LedgerCellStyleEditor(
    ISidePanelDialogs panels,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Fonts.IFontPickerFactory fonts,
    PulseOffice.UI.Controls.Borders.IBorderEditors borders,
    PulseOffice.UI.Controls.Fills.IFillEditors fills,
    ICellBorderFrames frames,
    IBorderFrameResolver resolver,
    FormatCellsServices services) : ILedgerCellStyleEditor
{
    public const string PanelKey = "styles.edit";
    public const string ReturnKey = "styles";

    public async Task<CellStyle?> EditAsync(Workbook workbook, NamedCellStyle named, string title, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(named);
        var look = workbook.NamedStyles.StyleOf(named);
        var view = new FormatCellsView(look, workbook.NumberFormats, texts, fonts, borders, fills, frames, false, false,
            services, Values.CellValue.Text(title), title, resolver);
        var result = await panels.ShowAsync<FormatCellsResult>(PanelKey, view.Build(), ct, ReturnKey).ConfigureAwait(true);
        return result is null ? null : Settled(result);
    }

    public CellStyle Settled(FormatCellsResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var edits = resolver.Resolve(result.BordersBefore, result.BordersAfter, resolver.Place(0, 0, 0, 0, 0, 0));
        return edits.IsEmpty ? result.Style : result.Style with { Borders = frames.Apply(result.Style.Borders, edits) };
    }
}
