using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public interface ISheetSelectionSet
{
    IReadOnlySet<int> Sheets { get; }

    void Select(IEnumerable<int> sheets);

    void Clear();

    event EventHandler? Changed;
}

public sealed class SheetSelectionSet : ISheetSelectionSet
{
    private readonly HashSet<int> _sheets = [];

    public IReadOnlySet<int> Sheets => _sheets;

    public event EventHandler? Changed;

    public void Select(IEnumerable<int> sheets)
    {
        ArgumentNullException.ThrowIfNull(sheets);

        _sheets.Clear();
        foreach (var index in sheets) _sheets.Add(index);

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        if (_sheets.Count == 0) return;

        _sheets.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class LedgerSelectionExtraCommands(
    IActiveSheetContext context,
    ISheetSelectionSet sheets,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.select.allSheets", _ =>
        {
            if (Context.Workbook is { } workbook)
            {
                sheets.Select(Enumerable.Range(0, workbook.Sheets.Count));
                status.Report(texts.Format("select.sheets.count", workbook.Sheets.Count));
            }

            return Task.CompletedTask;
        }),

        Command("ledger.select.sheets", ct => ChooseSheetsAsync(ct)),
        Command("ledger.select.nextSheet", _ => Extend(1)),
        Command("ledger.select.previousSheet", _ => Extend(-1)),
        Command("ledger.sheet.next", _ => Step(1)) with { DefaultGesture = "Ctrl+PageDown", EnabledWhen = _ => Target(1) >= 0 },
        Command("ledger.sheet.previous", _ => Step(-1)) with { DefaultGesture = "Ctrl+PageUp", EnabledWhen = _ => Target(-1) >= 0 },

        Command("ledger.select.unprotectedCells", _ =>
        {
            Restrict(address => !Locked(address), "select.unprotected.count");
            return Task.CompletedTask;
        }),

        Command("ledger.select.visibleRows", _ =>
        {
            RestrictRows();
            return Task.CompletedTask;
        }),

        Command("ledger.select.visibleColumns", _ =>
        {
            RestrictColumns();
            return Task.CompletedTask;
        }),
    ];

    private CommandDefinition Command(string id, Func<CancellationToken, Task> run) => Prototype(id) with
    {
        MenuPath = "edit/select",
        Surface = CommandSurface.Advanced,
        RequiredState = DocumentState.DocumentOpen,
        EnabledWhen = _ => Context.HasTarget,
        Execute = (_, ct) => run(ct),
    };

    private async Task ChooseSheetsAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var fields = workbook.Sheets
            .Select((sheet, index) => (FormField)new CheckField(
                $"sheet{index}", sheet.Name, sheets.Sheets.Contains(index) || index == Context.SheetIndex))
            .ToList();

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["select.sheets.explanation"], fields, texts),
            new DialogOptions { TitleKey = "command.ledger.select.sheets.title" }, ct).ConfigureAwait(true);

        if (values is null) return;

        var chosen = Enumerable
            .Range(0, workbook.Sheets.Count)
            .Where(index => values.TryGetValue($"sheet{index}", out var value) && value is true)
            .ToList();

        sheets.Select(chosen);
        status.Report(texts.Format("select.sheets.count", chosen.Count));
    }

    private int Target(int direction)
    {
        if (!Context.HasTarget || Context.Workbook is not { } workbook) return -1;
        for (var index = Context.SheetIndex + direction; index >= 0 && index < workbook.Sheets.Count; index += direction)
            if (!workbook.Sheets[index].IsHidden) return index;
        return -1;
    }

    private Task Step(int direction)
    {
        if (Target(direction) is var index and >= 0)
        {
            sheets.Select([index]);
            Context.SelectSheet(index);
        }

        return Task.CompletedTask;
    }

    private Task Extend(int direction)
    {
        if (Context.Workbook is not { } workbook) return Task.CompletedTask;

        var current = sheets.Sheets.Count == 0 ? [Context.SheetIndex] : sheets.Sheets.ToHashSet();
        var next = Math.Clamp(Context.SheetIndex + direction, 0, workbook.Sheets.Count - 1);

        current.Add(next);
        sheets.Select(current);

        Context.SelectSheet(next);
        status.Report(texts.Format("select.sheets.count", current.Count));

        return Task.CompletedTask;
    }

    private bool Locked(CellAddress address)
    {
        if (Context.Workbook is not { } workbook) return false;

        var sheet = workbook.Sheets[Context.SheetIndex];

        return workbook.Styles.Get(sheet.StyleIdAt(address)).Locked;
    }

    private void Restrict(Func<CellAddress, bool> keep, string messageKey)
    {
        if (Context.Workbook is not { } workbook) return;
        var sheet = workbook.Sheets[Context.SheetIndex];
        var chosen = DistinctAreas.Select(area => BoundedToUsed(sheet, area)).OfType<CellRange>()
            .SelectMany(area => area.Cells()).Where(keep).ToList();
        Choose(Geometry.Covering(chosen), chosen.Count, messageKey);
    }

    private void RestrictRows()
    {
        if (Context.Workbook is not { } workbook) return;
        var layout = workbook.Sheets[Context.SheetIndex].Layout;
        var parts = Context.Areas.Select(area => (Area: area, Spans: Visible(area.Start.Row, area.End.Row, row => !layout.IsRowHidden(row)))).ToList();
        Choose(
            [.. parts.SelectMany(part => part.Spans.Select(span => new CellRange(
                new CellAddress(span.First, part.Area.Start.Column), new CellAddress(span.Last, part.Area.End.Column))))],
            Geometry.Spans(parts.SelectMany(part => part.Spans)).Sum(span => span.Length), "select.visibleRows.count");
    }

    private void RestrictColumns()
    {
        if (Context.Workbook is not { } workbook) return;
        var layout = workbook.Sheets[Context.SheetIndex].Layout;
        var parts = Context.Areas.Select(area => (Area: area, Spans: Visible(area.Start.Column, area.End.Column, column => !layout.IsColumnHidden(column)))).ToList();
        Choose(
            [.. parts.SelectMany(part => part.Spans.Select(span => new CellRange(
                new CellAddress(part.Area.Start.Row, span.First), new CellAddress(part.Area.End.Row, span.Last))))],
            Geometry.Spans(parts.SelectMany(part => part.Spans)).Sum(span => span.Length), "select.visibleColumns.count");
    }

    private IReadOnlyList<IndexSpan> Visible(int first, int last, Func<int, bool> shown)
    {
        var spans = new List<IndexSpan>();
        var start = -1;
        for (var index = first; index <= last + 1; index++)
        {
            if (index <= last && shown(index))
            {
                if (start < 0) start = index;
            }
            else if (start >= 0)
            {
                spans.Add(new IndexSpan(start, index - 1));
                start = -1;
            }
        }
        return spans;
    }

    private void Choose(IReadOnlyList<CellRange> areas, int count, string messageKey)
    {
        if (areas.Count == 0)
        {
            status.Report(texts["select.nothing"], NotificationSeverity.Warning);
            return;
        }
        Context.SelectAreas(areas);
        status.Report(texts.Format(messageKey, count));
    }
}
