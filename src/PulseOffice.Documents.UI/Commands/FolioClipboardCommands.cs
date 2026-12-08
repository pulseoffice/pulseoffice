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
    IExchangePasteChooser chooser) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.clipboard.pasteUnformatted") with { DefaultGesture = "Ctrl+Alt+Shift+V", Execute = (_, ct) => exchange.PasteAsync(ModuleKind.Documents, ExchangePasteMode.UnformattedText, ct) },
        Editing("folio.clipboard.pasteSpecial") with { DefaultGesture = "Ctrl+Shift+V", Execute = (_, ct) => SpecialAsync(ct) },
        Editing("folio.clipboard.pasteNestedTable") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { InTable: true } editor && !editor.ReadOnly() && tables.HoldsTable(Fragment),
            Execute = (_, _) => Run(editor =>
            {
                if (Fragment is not { } fragment) return;
                editor.Paste(editor.Tables.Editing.Locate(editor.Document, editor.Caret.ParagraphId) is { } at
                    ? tables.FittedInto(fragment, ContentWidth(at))
                    : fragment);
            }),
        },
        Table("folio.clipboard.pasteRowsBefore", rows: true),
        Table("folio.clipboard.pasteColumnsBefore", rows: false),
    ];

    private DocumentFragment? Fragment => exchange.Last?.NativeFrom<FolioNative>(ModuleKind.Documents)?.Fragment;

    private CommandDefinition Table(string id, bool rows) =>
        Editing(id) with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { InTable: true } editor && !editor.ReadOnly() && tables.HoldsTable(Fragment),
            Execute = (_, _) => Run(editor =>
            {
                if (editor.Tables.Editing.Locate(editor.Document, editor.Caret.ParagraphId) is not { } at || Fragment is not { } fragment) return;
                editor.Change(() =>
                {
                    if (rows) tables.PasteRows(editor.Document, editor.History, at, fragment);
                    else tables.PasteColumns(editor.Document, editor.History, at, fragment);
                });
            }),
        };

    private static PulseOffice.Foundation.Units.Twip ContentWidth(PulseOffice.Documents.Editing.TableCellLocation at)
    {
        var cell = at.Table.Rows[at.Row].Cells[at.Column];
        var span = Math.Clamp(cell.ColumnSpan, 1, Math.Max(1, at.Table.Columns.Count - at.Column));
        var width = at.Table.Columns.Skip(at.Column).Take(span).Sum(column => column.Value);
        var inset = cell.Padding is { } padding ? padding.Left + padding.Right : DefaultCellInsetPoints;
        return new PulseOffice.Foundation.Units.Twip(Math.Max(0, width - PulseOffice.Foundation.Units.Twip.FromPoints(inset).Value));
    }

    private const double DefaultCellInsetPoints = 11.4;

    private Task Run(Action<FolioEditor> action)
    {
        if (Editor is { } editor) action(editor);
        return Task.CompletedTask;
    }

    private async Task SpecialAsync(CancellationToken ct)
    {
        if (Editor is null) return;
        var package = await exchange.CurrentAsync(ct).ConfigureAwait(true);
        var modes = exchange.Modes(ModuleKind.Documents, package);
        if (await chooser.ChooseAsync(modes, "command.folio.clipboard.pasteSpecial.title", ct).ConfigureAwait(true) is { } mode)
            exchange.Receive(ModuleKind.Documents, package, mode);
    }
}
