using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public interface ILedgerFillToPrompt
{
    Task<CellAddress?> AskAsync(CellRange source, CancellationToken ct);
}

public sealed class LedgerFillToPrompt(
    IActiveSheetContext context,
    IPopoverService popovers,
    ISheetReferenceSources sources,
    ISheetReferenceReader reader,
    ITextCatalog texts) : ILedgerFillToPrompt
{
    public async Task<CellAddress?> AskAsync(CellRange source, CancellationToken ct)
    {
        if (context.Workbook is not { } workbook) return null;
        var sheetIndex = context.SheetIndex;
        var form = new FormPromptView(
            texts["ledger.fillTo.explanation"],
            [new RangeField("target", texts["ledger.fillTo.target"], new CellAddress(Math.Min(source.End.Row + 1, CellAddress.MaxRows - 1), source.Start.Column).ToString(), sources.For(ReferenceShape.Cell))],
            texts);
        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form, new DialogOptions { TitleKey = "ledger.fillTo.title" }, ct).ConfigureAwait(true);
        if (values is null || !values.TryGetValue("target", out var text)) return null;
        return reader.ReadLocal(workbook, text?.ToString() ?? string.Empty, sheetIndex, ReferenceShape.Cell)?.Start;
    }
}
