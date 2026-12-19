using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing.Tables;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Exchange;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Exchange;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioClipboardCommands(
    IActiveFolioContext context,
    IObjectExchange exchange,
    ITablePasting tables,
    IExchangePasteChooser chooser,
    IFolioRichTransfer richText,
    PulseOffice.UI.Controls.Services.IStatusBarService status,
    PulseOffice.Localization.ITextCatalog texts) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.clipboard.pasteUnformatted") with { DefaultGesture = "Ctrl+Alt+Shift+V", Execute = (_, ct) => exchange.PasteAsync(ModuleKind.Documents, ExchangePasteMode.UnformattedText, ct) },
        Editing("folio.clipboard.pasteSpecial") with { DefaultGesture = "Ctrl+Shift+V", Execute = (_, ct) => SpecialAsync(ct) },
        Editing("folio.clipboard.pasteNestedTable") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => CanPasteTable,
            Execute = (_, ct) => WithTableAsync((editor, fragment) =>
                editor.Paste(editor.Tables.Editing.Locate(editor.Document, editor.Caret.ParagraphId) is { } at
                    ? tables.FittedInto(fragment, ContentWidth(editor, at))
                    : fragment), ct),
        },
        Table("folio.clipboard.pasteRowsBefore", rows: true),
        Table("folio.clipboard.pasteColumnsBefore", rows: false),
    ];

    private bool CanPasteTable => Editor is { InTable: true } editor && !editor.ReadOnly() && exchange.CanPaste(ModuleKind.Documents);

    private async Task WithTableAsync(Action<FolioEditor, DocumentFragment> paste, CancellationToken ct)
    {
        if (Editor is null) return;
        var package = await exchange.CurrentAsync(ct).ConfigureAwait(true);
        var fragment = package.NativeFrom<FolioNative>(ModuleKind.Documents)?.Fragment ?? richText.Import(package);
        if (Editor is not { } editor) return;
        if (!tables.HoldsTable(fragment))
        {
            status.Report(texts["status.paste.noTable"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Info);
            return;
        }
        paste(editor, fragment!);
    }

    private CommandDefinition Table(string id, bool rows) =>
        Editing(id) with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => CanPasteTable,
            Execute = (_, ct) => WithTableAsync((editor, fragment) =>
            {
                if (editor.Tables.Editing.Locate(editor.Document, editor.Caret.ParagraphId) is not { } at) return;
                editor.Change(() =>
                {
                    if (rows) tables.PasteRows(editor.Document, editor.History, at, fragment);
                    else tables.PasteColumns(editor.Document, editor.History, at, fragment);
                });
            }, ct),
        };

    private static PulseOffice.Foundation.Units.Twip ContentWidth(FolioEditor editor, PulseOffice.Documents.Editing.TableCellLocation at)
    {
        var cell = at.Table.Rows[at.Row].Cells[at.Column];
        var span = Math.Clamp(cell.ColumnSpan, 1, Math.Max(1, at.Table.Columns.Count - at.Column));
        var width = at.Table.Columns.Skip(at.Column).Take(span).Sum(column => column.Value);
        var style = new PulseOffice.Documents.Styles.TableAppearance(editor.Services.Styles).Style(editor.Document.Styles, at.Table);
        var border = style.BorderWidth ?? 0;
        var inset = cell.Padding is { } padding
            ? padding.Left + padding.Right + border
            : 2 * (style.CellPadding ?? DefaultFlow.TableCellPadding) + border;
        return new PulseOffice.Foundation.Units.Twip(Math.Max(0, width - PulseOffice.Foundation.Units.Twip.FromPoints(inset).Value));
    }

    private static readonly PulseOffice.Documents.Layout.Flow.PageFlowOptions DefaultFlow = new();

    private async Task SpecialAsync(CancellationToken ct)
    {
        if (Editor is null) return;
        var package = await exchange.CurrentAsync(ct).ConfigureAwait(true);
        var modes = exchange.Modes(ModuleKind.Documents, package);
        if (await chooser.ChooseAsync(modes, "command.folio.clipboard.pasteSpecial.title", ct).ConfigureAwait(true) is { } mode)
            exchange.Receive(ModuleKind.Documents, package, mode);
    }
}
