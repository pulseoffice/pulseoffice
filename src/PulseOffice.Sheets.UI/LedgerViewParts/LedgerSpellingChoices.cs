using Avalonia.Controls;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerSpellingChoices(Workbook workbook, SheetGridView grid, SheetSelection selection,
    LedgerCellWriter writer, IContextMenuFactory? contextMenus, PulseOffice.Localization.ITextCatalog texts)
{
    private const string EditorMenuRoot = "ledgereditor";

    public PulseOffice.UI.Controls.Spelling.ISpellingMenu? Menu { get; set; }

    public void OpenEditorSpelling(TextBox box, Avalonia.Input.ContextRequestedEventArgs args, Func<int, string> scope)
    {
        if (contextMenus is null) return;
        List<ContextMenuChoice> choices = [.. SpellingOf(box, args, scope), .. Clipboard(box)];
        if (choices.Count == 0) return;
        args.Handled = true;
        contextMenus.Open(EditorMenuRoot, box, () => box.Focus(), choices);
    }

    private IEnumerable<ContextMenuChoice> Clipboard(TextBox box)
    {
        if (box.SelectionStart != box.SelectionEnd)
        {
            if (!box.IsReadOnly) yield return new ContextMenuChoice(texts["command.ledger.clipboard.cut.title"], box.Cut);
            yield return new ContextMenuChoice(texts["command.ledger.clipboard.copy.title"], box.Copy);
        }
        if (!box.IsReadOnly) yield return new ContextMenuChoice(texts["command.ledger.clipboard.paste.title"], box.Paste);
    }

    private IReadOnlyList<ContextMenuChoice> SpellingOf(TextBox box, Avalonia.Input.ContextRequestedEventArgs args, Func<int, string> scope)
    {
        if (Menu is null || grid.Spelling is not { Enabled: true } spelling) return [];
        if (box.Text is { } typed && typed.StartsWith('=')) return [];
        var index = grid.SheetIndex;
        if (index < 0 || index >= workbook.Sheets.Count) return [];
        var language = spelling.LanguageOf(workbook, workbook.Sheets[index], selection.Active).Canonical;
        return args.TryGetPosition(box, out var pointer) ? Menu.Choices(box, pointer, language, scope) : Menu.Choices(box, language, scope);
    }

    public IReadOnlyList<ContextMenuChoice> ForCell(CellAddress address, int? offset)
    {
        var index = grid.SheetIndex;
        if (Menu is null || grid.Spelling is not { Enabled: true } spelling || index < 0 || index >= workbook.Sheets.Count) return [];
        var sheet = workbook.Sheets[index];
        var cell = sheet[address];
        if (cell.HasFormula || cell.Value.Kind != PulseOffice.Sheets.Values.ValueKind.Text) return [];
        var text = cell.Value.AsText();
        var at = offset ?? spelling.MistakesIn(workbook, sheet, address).FirstOrDefault()?.Word.Start;
        if (at is not { } start) return [];
        return Menu.Choices(new PulseOffice.UI.Controls.Spelling.SpellingSpot(text, start, spelling.LanguageOf(workbook, sheet, address).Canonical,
            spelling.ScopeOf(sheet, address), (word, replacement) => writer.Write(text[..word.Start] + replacement + text[word.End..], address, index)));
    }
}
