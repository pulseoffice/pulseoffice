using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.Exchange;

namespace PulseOffice.Sheets.UI;

public interface ISheetClipboardService
{
    bool HasContent { get; }

    Task CopyAsync(CancellationToken ct = default);
    Task CutAsync(CancellationToken ct = default);
    Task PasteAsync(PasteParts parts = PasteParts.Everything, CancellationToken ct = default);

    Task PasteAsync(PasteRequest request, CancellationToken ct = default);
}

public sealed class SheetClipboardService(
    IObjectExchange exchange,
    ILedgerExchange ledger,
    IExchangePasteNotices? notices = null,
    PulseOffice.UI.Controls.Exchange.IPasteOptionsOffer? offer = null,
    PulseOffice.Localization.ITextCatalog? texts = null,
    IEnumerable<PulseOffice.UI.Controls.Exchange.IPastedContentPlace>? places = null) : ISheetClipboardService
{
    public bool HasContent => exchange.CanPaste(ModuleKind.Sheets);

    public Task CopyAsync(CancellationToken ct = default) => exchange.CopyAsync(ModuleKind.Sheets, ct);

    public Task CutAsync(CancellationToken ct = default) => exchange.CutAsync(ModuleKind.Sheets, ct);

    public Task PasteAsync(PasteParts parts = PasteParts.Everything, CancellationToken ct = default) =>
        PasteAsync(new PasteRequest { Parts = parts }, ct);

    public async Task PasteAsync(PasteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!ledger.CanReceive) return;
        var package = await exchange.CurrentAsync(ct).ConfigureAwait(true);
        if (package.IsEmpty) notices?.NothingToPaste(ModuleKind.Sheets);
        if (ledger.Modes(package) is not [var mode, ..] || !ledger.Receive(package, mode, request)) return;
        if (mode == ExchangePasteMode.Cells && request.Parts == PasteParts.Everything && offer is not null && texts is not null)
            offer.Offer([.. Choices.Select(choice => new PulseOffice.UI.Controls.Exchange.PasteOption(
                texts["ledger.pasteOption." + choice.Key], texts["ledger.pasteOption." + choice.Key + ".description"],
                () => ledger.Receive(package, mode, choice.Request)))], 0,
                places?.FirstOrDefault(place => place.Module == ModuleKind.Sheets)?.Current());
    }

    private static readonly (string Key, PasteRequest Request)[] Choices =
    [
        ("everything", new PasteRequest { Parts = PasteParts.Everything }),
        ("formulas", new PasteRequest { Parts = PasteParts.Values | PasteParts.Formulas }),
        ("values", new PasteRequest { Parts = PasteParts.ValuesOnly }),
        ("formatting", new PasteRequest { Parts = PasteParts.StylesOnly }),
        ("transpose", new PasteRequest { Parts = PasteParts.Everything, Transpose = true }),
        ("noFormatting", new PasteRequest { Parts = PasteParts.Values | PasteParts.Formulas | PasteParts.Comments | PasteParts.Validation }),
    ];
}
