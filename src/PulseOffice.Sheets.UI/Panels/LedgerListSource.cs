using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Sheets.UI.Panels;

public abstract class LedgerListSource : IListPanelSource
{
    protected LedgerListSource(IActiveSheetContext context)
    {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        Context.TargetChanged += (_, _) => Raise();
    }

    public event EventHandler? Changed;

    protected IActiveSheetContext Context { get; }

    public abstract string Name { get; }

    public abstract string EmptyText { get; }

    public virtual string? Hint => null;

    public virtual string? DefaultAction => null;

    public abstract IReadOnlyList<ListPanelAction> Actions { get; }

    public UndoStack? History => Context.History;

    public IReadOnlyList<ListPanelRow> Rows() => Context.Workbook is { } workbook ? Rows(workbook) : [];

    public bool CanAct(string action, ListPanelRow? row) => Context.Workbook is { } workbook && CanAct(workbook, action, row);

    public Task ActAsync(string action, ListPanelRow? row, CancellationToken ct) =>
        Context.Workbook is { } workbook ? ActAsync(workbook, action, row, ct) : Task.CompletedTask;

    public void GoTo(ListPanelRow row)
    {
        if (Context.Workbook is { } workbook) GoTo(workbook, row);
    }

    protected abstract IReadOnlyList<ListPanelRow> Rows(Workbook workbook);

    protected virtual bool CanAct(Workbook workbook, string action, ListPanelRow? row) => true;

    protected abstract Task ActAsync(Workbook workbook, string action, ListPanelRow? row, CancellationToken ct);

    protected abstract void GoTo(Workbook workbook, ListPanelRow row);

    protected void Raise() => Changed?.Invoke(this, EventArgs.Empty);

    protected void Reveal(int sheetIndex, CellRange range) => Reveal(sheetIndex, [range]);

    protected void Reveal(int sheetIndex, IReadOnlyList<CellRange> areas)
    {
        if (Context.SheetIndex != sheetIndex) Context.SelectSheet(sheetIndex);
        Context.SelectAreas(areas);
        Context.RevealCell(areas[0].Start);
    }
}
