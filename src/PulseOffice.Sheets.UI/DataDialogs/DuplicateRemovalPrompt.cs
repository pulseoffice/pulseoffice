using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Lists;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed record DuplicateRemovalChoice(bool HasHeader, IReadOnlyList<int> KeyColumns, bool CaseSensitive = false);

public interface IDuplicateRemovalPrompt
{
    Task<DuplicateRemovalChoice?> AskAsync(Worksheet sheet, CellRange range, CancellationToken ct);

    Task<DuplicateRemovalChoice?> AskAsync(
        Worksheet sheet, CellRange range, PulseOffice.Document.Commands.UndoStack? history, Action<DuplicateRemovalChoice> preview, CancellationToken ct) =>
        AskAsync(sheet, range, ct);
}

public sealed class DuplicateRemovalPrompt(
    IDialogService dialogs, IHeaderRowDetector headers, ITextCatalog texts, PulseOffice.UI.Controls.Panels.ILivePreviewPanels? live = null)
    : IDuplicateRemovalPrompt
{
    public const string PanelKey = "removeDuplicates";

    public Task<DuplicateRemovalChoice?> AskAsync(Worksheet sheet, CellRange range, CancellationToken ct) =>
        AskAsync(sheet, range, null, _ => { }, ct);

    public async Task<DuplicateRemovalChoice?> AskAsync(
        Worksheet sheet, CellRange range, PulseOffice.Document.Commands.UndoStack? history, Action<DuplicateRemovalChoice> preview, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(preview);

        var labels = Enumerable.Range(range.Start.Column, range.ColumnCount)
            .Select(column => Label(sheet, range.Start.Row, column))
            .ToList();

        var form = new FormPromptView(texts["duplicates.explanation"],
        [
            new CheckField("header", texts["tools.hasHeader"], headers.LooksLikeHeader(sheet, range)),
            new ChecklistField("columns", texts["duplicates.columns"], labels, labels),
            new CheckField("case", texts["duplicates.caseSensitive"], false),
        ], texts);

        var answers = live is not null && history is not null
            ? await live.EditAsync<Dictionary<string, object>>(history, PanelKey, texts["command.ledger.data.removeDuplicates.title"],
                new PulseOffice.UI.Controls.Panels.LivePreviewForm(form), shown => preview(Choice(shown, labels, range)), ct).ConfigureAwait(true)
            : await dialogs.ShowAsync<Dictionary<string, object>>(form,
                new DialogOptions { TitleKey = "dialog.removeDuplicates.title", PreferredWidth = 420 }, ct).ConfigureAwait(true);

        return answers is null ? null : Choice(answers, labels, range);
    }

    private static DuplicateRemovalChoice Choice(IReadOnlyDictionary<string, object> answers, IReadOnlyList<string> labels, CellRange range)
    {
        var chosen = answers.GetValueOrDefault("columns") as IReadOnlyList<string> ?? [];
        var columns = labels
            .Select((label, offset) => (label, column: range.Start.Column + offset))
            .Where(entry => chosen.Contains(entry.label))
            .Select(entry => entry.column)
            .ToList();

        return new DuplicateRemovalChoice(
            answers.GetValueOrDefault("header") is true, columns, answers.GetValueOrDefault("case") is true);
    }

    private string Label(Worksheet sheet, int row, int column)
    {
        var letter = CellAddress.ColumnName(column);
        var value = sheet.GetValue(new CellAddress(row, column));
        return value.IsEmpty ? texts.Format("duplicates.column", letter) : texts.Format("duplicates.columnNamed", letter, value.ToString());
    }
}
