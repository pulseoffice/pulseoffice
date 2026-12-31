using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Shell;

namespace PulseOffice.Sheets.UI;

public sealed class FocusedSheetContext : IActiveSheetContext
{
    private readonly IWindowScopedSlots<ActiveSheetContext> _slots;

    public FocusedSheetContext(IWindowScopedSlots<ActiveSheetContext> slots)
    {
        _slots = slots ?? throw new ArgumentNullException(nameof(slots));
        foreach (var slot in slots.All)
        {
            slot.TargetChanged += OnSlotChanged;
            slot.SelectionChanged += OnSlotSelectionChanged;
        }
        slots.SlotCreated += (_, slot) =>
        {
            slot.TargetChanged += OnSlotChanged;
            slot.SelectionChanged += OnSlotSelectionChanged;
        };
        slots.SlotDropped += (_, slot) =>
        {
            slot.TargetChanged -= OnSlotChanged;
            slot.SelectionChanged -= OnSlotSelectionChanged;
        };
        slots.FocusChanged += (_, _) => TargetChanged?.Invoke(this, EventArgs.Empty);
    }

    private ActiveSheetContext Current => _slots.Current;

    public event EventHandler? TargetChanged;

    private void OnSlotChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, Current)) TargetChanged?.Invoke(this, e);
    }

    public event EventHandler? SelectionChanged;

    private void OnSlotSelectionChanged(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, Current)) SelectionChanged?.Invoke(this, e);
    }

    public void NotifySelectionChanged(Control owner)
    {
        foreach (var slot in _slots.All)
            if (ReferenceEquals(_slots.OwnerOf(slot), owner)) slot.NotifySelectionChanged(owner);
    }

    public Workbook? Workbook => Current.Workbook;

    public int SheetIndex => Current.SheetIndex;

    public CellRange Selection => Current.Selection;

    public CellAddress ActiveCell => Current.ActiveCell;

    public UndoStack? History => Current.History;

    public Engine.Recalculation.CalculationEngine? Engine => Current.Engine;

    public double Zoom => Current.Zoom;

    public PlacedObject? SelectedObject => Current.SelectedObject;

    public IReadOnlyList<PlacedObject> SelectedObjects => Current.SelectedObjects;

    public bool PanesAreSplit => Current.PanesAreSplit;

    public ISheetTabSurface? Tabs => Current.Tabs;

    public ShapeText.ISheetShapeText? ShapeText => Current.ShapeText;

    public void Focus(SheetInputArea area) => Current.Focus(area);

    public IReadOnlyList<CellRange> Areas => Current.Areas;

    public void SelectRange(CellRange range) => Current.SelectRange(range);

    public void SelectAreas(IReadOnlyList<CellRange> areas, CellAddress? active = null) => Current.SelectAreas(areas, active);

    public IDisposable? WithinArea(CellRange area) => Current.WithinArea(area);

    public bool AddsToSelection { get => Current.AddsToSelection; set => Current.AddsToSelection = value; }

    public void RevealCell(CellAddress address) => Current.RevealCell(address);

    public VisibleRange? VisibleCells => Current.VisibleCells;

    public void EditShapeText(ShapeTextRequest request) => Current.EditShapeText(request);

    public PulseOffice.UI.Controls.Review.CommentPlace? CommentAnchorAt(CellAddress address) => Current.CommentAnchorAt(address);

    public bool ViewOption(string key) => Current.ViewOption(key);

    public void ToggleViewOption(string key) => Current.ToggleViewOption(key);

    public void SelectObject(PlacedObject? placed) => Current.SelectObject(placed);

    public void SelectObjects(IEnumerable<PlacedObject> objects) => Current.SelectObjects(objects);

    public void SelectSheet(int index) => Current.SelectSheet(index);

    public bool NudgeObjects(PulseOffice.UI.Controls.Shapes.ObjectNudge nudge) => Current.NudgeObjects(nudge);

    public PulseOffice.UI.Controls.Formatting.ObjectPlace? PlaceOf(PlacedObject placed) => Current.PlaceOf(placed);

    public PulseOffice.UI.Controls.Formatting.ObjectPlace? SelectionPlace() => Current.SelectionPlace();

    public void Attach(SheetTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _slots.Own(Current, null);
        Current.Attach(target);
    }

    public void Detach(Workbook workbook) => Current.Detach(workbook);

    public void Attach(Control owner, SheetTarget target)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(target);
        var slot = _slots.SlotFor(owner);
        foreach (var other in _slots.All)
            if (!ReferenceEquals(other, slot) && ReferenceEquals(_slots.OwnerOf(other), owner)) Release(other);
        _slots.Own(slot, owner);
        slot.Attach(target);
    }

    public void Detach(Control owner, Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(owner);
        foreach (var slot in _slots.All)
            if (ReferenceEquals(_slots.OwnerOf(slot), owner) && ReferenceEquals(slot.Workbook, workbook)) Release(slot);
    }

    private void Release(ActiveSheetContext slot)
    {
        _slots.Own(slot, null);
        if (slot.Workbook is { } workbook) slot.Detach(workbook);
    }

    public void RequestRefresh() => Current.RequestRefresh();

    public bool InsertIntoEntry(string text) => Current.InsertIntoEntry(text);

    public bool EditEntry(string text, int selectionStart, int selectionLength) => Current.EditEntry(text, selectionStart, selectionLength);

    public bool CommitEntry() => Current.CommitEntry();

    public void FreezePanes(int rows, int columns) => Current.FreezePanes(rows, columns);

    public void SplitPanes(int rows, int columns) => Current.SplitPanes(rows, columns);

    public void ApplyRowFilter(Worksheet sheet, IReadOnlySet<int>? hiddenRows) => Current.ApplyRowFilter(sheet, hiddenRows);

    public void SetZoom(double zoom) => Current.SetZoom(zoom);

    public IDisposable? BeginReferencePick(ISheetReferencePickSink sink) => Current.BeginReferencePick(sink);
}
