using PulseOffice.Sheets.Styling;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets.Engine.Operations;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Charts;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.Foundation.Units;
using PulseOffice.Drawing.Freeform;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.Document.Forms;
using PulseOffice.UI.Theming;
using PulseOffice.UI.Controls.Drawing;
using PulseOffice.Sheets.UI.GridParts;

namespace PulseOffice.Sheets.UI;

public sealed record FormControlInteractionEventArgs(PlacedObject Placed, FormControlProperties Properties);

public sealed class SheetGridView : PulseOffice.UI.Controls.Theming.ThemedSurface, PulseOffice.UI.Controls.Services.IDocumentSurface, IGridSurface, PulseOffice.UI.Controls.Accessibility.IAccessibleSurface
{
    public const double MinimumZoom = 0.1;
    public const double MaximumZoom = 4.0;

    private const double AccessibleWidth = 255;

    private readonly CalculationEngine _engine;
    private readonly ICellPresenter _presenter;
    private readonly SheetSelection _selection;
    private readonly IGridTheme _theme;
    private readonly SheetGridParts _parts;
    private readonly PulseOffice.UI.Controls.Shortcuts.TypingChordGuard _chords = new();
    private readonly PulseOffice.Sheets.Engine.Parsing.SheetNameQuoting _sheetQuoting = new();

    public SheetGridView(
        CalculationEngine engine, ICellPresenter presenter,
        ConditionalFormattingEvaluator conditional, SheetSelection selection, int sheetIndex = 0,
        IFormControlBinding? formBinding = null,
        IFormControlInteraction? formInteraction = null,
        IFormControlRenderer? formRenderer = null,
        PulseOffice.Formulas.IFormulaParser? formulaParser = null,
        PulseOffice.UI.Controls.Formulas.IFormulaRenderer? formulaRenderer = null,
        IObjectManipulator? manipulator = null,
        IPathNormalizer? normalizer = null,
        IDrawingObjectRenderer? objectRenderer = null,
        IObjectOrdering? ordering = null,
        PulseOffice.UI.Controls.Objects.IPackagedObjectRenderer? packagedRenderer = null,
        IPathEditing? pathEditing = null,
        ISignatureLineRenderer? signatureRenderer = null,
        Engine.Operations.ISparklineData? sparklines = null,
        IAdjustHandleChrome? adjusting = null,
        IObjectFrameChrome? frame = null,
        IGroupChildLinks? groupLinks = null,
        PulseOffice.UI.Controls.Links.ILinkTips? linkTips = null,
        IObjectNudgeKeys? nudges = null,
        IFormControlFieldEditor? fieldEditor = null)
    {
        this.KeepsLeftToRight();
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _chords.Attach(this);
        _theme = new ResourceGridTheme(this);

        var handles = manipulator ?? new ObjectManipulator();
        var dependencies = new SheetGridDependencies(
            _engine, _presenter, conditional ?? throw new ArgumentNullException(nameof(conditional)), _selection, sheetIndex,
            formBinding ?? new FormControlBinding(new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale()),
            formInteraction ?? new FormControlInteraction(),
            formRenderer ?? new FormControlRenderer(),
            formulaParser ?? new PulseOffice.Formulas.FormulaParser(),
            formulaRenderer ?? new PulseOffice.UI.Controls.Formulas.FormulaRenderer(),
            handles,
            normalizer ?? new PathNormalizer(),
            objectRenderer ?? new DrawingObjectRenderer(),
            ordering ?? new ObjectOrdering(),
            packagedRenderer ?? new PulseOffice.UI.Controls.Objects.PackagedObjectRenderer(),
            pathEditing ?? new PathEditing(),
            signatureRenderer ?? new SignatureLineRenderer(),
            sparklines ?? new Engine.Operations.SparklineData(),
            adjusting ?? new AdjustHandleChrome(),
            frame ?? new ObjectFrameChrome(handles, new FrameStyles().Filled),
            groupLinks ?? new GroupChildLinks(),
            linkTips ?? new PulseOffice.UI.Controls.Links.LinkTips(),
            nudges ?? new ObjectNudgeKeys(),
            fieldEditor ?? new FormControlFieldEditor(new PulseOffice.UI.Controls.Lists.ChoiceListPopup(takesKeyboard: true), new FieldTextPopup()));

        _parts = new SheetGridPartsFactory().Create(dependencies, this, this, _theme, () => Bounds.Size, _chords);
        _parts.Overlay.PageBreaksOutdated += InvalidateVisual;

        Focusable = true;
        ClipToBounds = true;

        _selection.Changed += (_, _) =>
        {
            InvalidateVisual();
            AccessibleValueChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    public Avalonia.Automation.Peers.AutomationControlType AccessibleRole => Avalonia.Automation.Peers.AutomationControlType.DataGrid;

    public string AccessibleValue
    {
        get
        {
            var address = _selection.Active;
            var place = _sheetQuoting.Quoted(_engine.Workbook.Sheets[Viewport.SheetIndex].Name) + SheetSeparator() + address;
            return PresentedText(address) is { Length: > 0 } shown ? $"{place}: {shown}" : place;
        }
    }

    public Func<char> SheetSeparator { get; init; } = () => '.';

    public event EventHandler? AccessibleValueChanged;

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.AccessibleSurfacePeer(this, this);

    private GridViewport Viewport => _parts.Viewport;

    private GridDisplayOptions Options => _parts.Options;

    internal PulseOffice.Sheets.Printing.SheetPageBreaks AutomaticPageBreaks => Options.AutomaticPageBreaks;

    private GridNotifications Events => _parts.Notifications;

    public IChartDataExtractor ChartData { get => _parts.Services.ChartData; init => _parts.Services.ChartData = value; }

    public ChartRenderer ChartRenderer { get => _parts.Services.ChartRenderer; init => _parts.Services.ChartRenderer = value; }

    public PulseOffice.UI.Controls.Slicers.ISlicerRenderer SlicerRenderer { get => _parts.Services.SlicerRenderer; init => _parts.Services.SlicerRenderer = value; }

    public ICellOverflow Overflow { get => _parts.Services.Overflow; init => _parts.Services.Overflow = value; }

    public ICellTextPlacement TextPlacement { get => _parts.Services.TextPlacement; init => _parts.Services.TextPlacement = value; }

    public ISparklinePainter SparklinePainter { get => _parts.Services.SparklinePainter; init => _parts.Services.SparklinePainter = value; }

    public ICellTextComposer TextComposer { get => _parts.Services.TextComposer; init => _parts.Services.TextComposer = value; }

    public ICellNavigator Navigator { get => _parts.Services.Navigator; init => _parts.Services.Navigator = value; }

    public string PresentedText(CellAddress address)
    {
        var sheet = _engine.Workbook.Sheets[Viewport.SheetIndex];
        var cell = sheet[address] with { StyleId = sheet.StyleIdAt(address) };
        if (cell.Value.IsEmpty && !cell.HasFormula) return string.Empty;
        return _presenter.Present(cell, _engine.Workbook.Styles, _engine.Workbook.NumberFormats, AccessibleWidth).Text;
    }

    public double Zoom
    {
        get => Viewport.Zoom;
        set
        {
            var clamped = Math.Clamp(value, MinimumZoom, MaximumZoom);
            if (Math.Abs(clamped - Viewport.Zoom) < 0.001) return;

            Viewport.Zoom = clamped;
            if (CurrentSheet() is { } sheet) sheet.Zoom = clamped;
            ZoomChanged?.Invoke(this, clamped);
            InvalidateVisual();
        }
    }

    public event EventHandler<double>? ZoomChanged;

    public event EventHandler? PointerSelectionEnded;

    public GridGeometry Geometry => Viewport.Geometry;

    public Rect ObjectBounds(PlacedObject placed) => Viewport.BoundsOf(placed);

    public Rect ActiveCellBounds() => CellBounds(_selection.Active);

    public bool ShowsCell(CellAddress address)
    {
        var cell = Viewport.CellRect(address);
        var area = Viewport.GridArea();
        var scrolled = Viewport.ScrollableArea();
        var left = address.Column < Geometry.FrozenColumns ? area.X : scrolled.X;
        var top = address.Row < Geometry.FrozenRows ? area.Y : scrolled.Y;
        return cell.X >= left - 0.5 && cell.Y >= top - 0.5 && cell.X < area.Right && cell.Y < area.Bottom;
    }

    public int SheetIndex
    {
        get => Viewport.SheetIndex;
        set
        {
            _objectSheet ??= CurrentSheet();
            Viewport.SheetIndex = value;
            if (CurrentSheet() is { } shown) _engine.Workbook.ActiveSheet = shown;
            LeaveObjectsOfAnotherSheet();
            Viewport.ApplyFrozenPanes();
            ApplySheetView();
            InvalidateVisual();
        }
    }

    public void ApplySheetView()
    {
        if (CurrentSheet() is not { } sheet) return;
        Options.ShowGridLines = sheet.ShowGridLines;
        Options.ShowFormulas = sheet.ShowFormulas;
        Viewport.ShowHeaders = sheet.ShowHeaders;
        Zoom = sheet.Zoom;
        InvalidateVisual();
    }

    private Worksheet? _objectSheet;

    private Worksheet? CurrentSheet() =>
        Viewport.SheetIndex >= 0 && Viewport.SheetIndex < _engine.Workbook.Sheets.Count ? _engine.Workbook.Sheets[Viewport.SheetIndex] : null;

    public bool ShowHeaders
    {
        get => Viewport.ShowHeaders;
        set
        {
            Viewport.ShowHeaders = value;
            if (CurrentSheet() is { } sheet) sheet.ShowHeaders = value;
            InvalidateVisual();
        }
    }

    public ICellLinkClicking CellLinks
    {
        get => Options.CellLinks;
        set => Options.CellLinks = value;
    }

    public ICellEnterMove EnterMove
    {
        get => Options.EnterMove;
        set => Options.EnterMove = value;
    }

    public GridParts.ICellErrorTips ErrorTips
    {
        get => Options.ErrorTips;
        set => Options.ErrorTips = value;
    }

    public Func<string, string> FormulaText
    {
        get => Options.FormulaText;
        set => Options.FormulaText = value;
    }

    public bool ShowFormulas
    {
        get => Options.ShowFormulas;
        set
        {
            Options.ShowFormulas = value;
            if (CurrentSheet() is { } sheet) sheet.ShowFormulas = value;
            InvalidateVisual();
        }
    }

    public bool ShowGridLines
    {
        get => Options.ShowGridLines;
        set
        {
            Options.ShowGridLines = value;
            if (CurrentSheet() is { } sheet) sheet.ShowGridLines = value;
            InvalidateVisual();
        }
    }

    public bool HighlightValues
    {
        get => Options.HighlightValues;
        set { Options.HighlightValues = value; InvalidateVisual(); }
    }

    public bool HighlightRowAndColumn
    {
        get => Options.HighlightRowAndColumn;
        set { Options.HighlightRowAndColumn = value; InvalidateVisual(); }
    }

    public bool ShowHiddenMarkers
    {
        get => Options.ShowHiddenMarkers;
        set { Options.ShowHiddenMarkers = value; InvalidateVisual(); }
    }

    public string PageLabelFormat
    {
        get => Options.PageLabelFormat;
        set => Options.PageLabelFormat = value;
    }

    public bool ShowPageBreaks
    {
        get => Options.ShowPageBreaks;
        set { Options.ShowPageBreaks = value; _parts.Overlay.ForgetPageBreaks(); InvalidateVisual(); }
    }

    public bool SnapToGrid { get; set; }

    public bool NudgeObjects(PulseOffice.UI.Controls.Shapes.ObjectNudge nudge) => _parts.Keyboard.NudgeObjects(nudge);

    public ISheetSpelling? Spelling
    {
        get => Options.Spelling;
        set
        {
            if (ReferenceEquals(Options.Spelling, value)) return;

            var attached = this.IsAttachedToVisualTree();
            if (attached && Options.Spelling is { } previous) previous.Changed -= SpellingChanged;

            Options.Spelling = value;

            if (attached && value is not null) value.Changed += SpellingChanged;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Options.Spelling is { } spelling) spelling.Changed += SpellingChanged;
        if (FindHighlights is { } found) found.Changed += SpellingChanged;
        if (CopyMarquee is { } marquee) marquee.Changed += MarqueeChanged;
        March();
        _parts.Drawing.Link();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (Options.Spelling is { } spelling) spelling.Changed -= SpellingChanged;
        if (FindHighlights is { } found) found.Changed -= SpellingChanged;
        if (CopyMarquee is { } marquee) marquee.Changed -= MarqueeChanged;
        _marching?.Stop();
        _parts.Drawing.Unlink();
        base.OnDetachedFromVisualTree(e);
    }

    private void SpellingChanged(object? sender, EventArgs e) => InvalidateVisual();

    private Avalonia.Threading.DispatcherTimer? _marching;

    private void MarqueeChanged(object? sender, EventArgs e)
    {
        March();
        InvalidateVisual();
    }

    private void March()
    {
        if (CopyMarquee is { IsShown: true } && this.IsAttachedToVisualTree())
        {
            _marching ??= new Avalonia.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(120), Avalonia.Threading.DispatcherPriority.Background, (_, _) =>
            {
                _parts.Overlay.AdvanceCopyFrame();
                InvalidateVisual();
            });
            _marching.Start();
        }
        else _marching?.Stop();
    }

    public ISheetCopyMarquee? CopyMarquee
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            var attached = this.IsAttachedToVisualTree();
            if (attached && field is { } previous) previous.Changed -= MarqueeChanged;
            field = value;
            if (attached && value is not null) value.Changed += MarqueeChanged;
            March();
            InvalidateVisual();
        }
    }

    public ILedgerFindHighlights? FindHighlights
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            var attached = this.IsAttachedToVisualTree();
            if (attached && field is { } previous) previous.Changed -= MarqueeChanged;
            field = value;
            if (attached && value is not null) value.Changed += MarqueeChanged;
            March();
            InvalidateVisual();
        }
    }

    public Func<IEnumerable<CellAddress>> StandingChoices { set => Options.StandingChoices = value; }

    public Func<CellAddress, bool> ChoicesAvailable
    {
        get => Options.ChoicesAvailable;
        set => Options.ChoicesAvailable = value;
    }

    public Rect ChoiceButtonBounds() => _parts.Overlay.ChoiceButtonBounds();

    public bool PickingReference
    {
        get => Options.PickingReference;
        set
        {
            if (Options.PickingReference == value) return;
            Options.PickingReference = value;
            _parts.Pointer.AbandonForReferencePick();
            InvalidateVisual();
        }
    }

    public bool DesignMode
    {
        get => Options.DesignMode;
        set
        {
            if (Options.DesignMode == value) return;

            Options.DesignMode = value;
            if (value) _parts.Pointer.AbandonControlScroll();
            InvalidateVisual();
        }
    }

    public PulseOffice.Drawing.Shapes.ShapeObject? LiveShape
    {
        get => Options.LiveShape;
        set { Options.LiveShape = value; InvalidateVisual(); }
    }

    public IDrawingToolState? Tools
    {
        get => _parts.Drawing.Tools;
        set => _parts.Drawing.Tools = value;
    }

    public void Refresh()
    {
        _parts.Overlay.ForgetPageBreaks();
        LeaveObjectsOfAnotherSheet();
        if (CurrentSheet() is { } sheet) _parts.Objects.Retain(sheet.Objects);
        InvalidateVisual();
    }

    private void LeaveObjectsOfAnotherSheet()
    {
        var sheet = CurrentSheet();
        if (ReferenceEquals(sheet, _objectSheet)) return;
        var leaving = _objectSheet is not null;
        _objectSheet = sheet;
        if (leaving) SelectObject(null);
    }

    public void ApplyRowFilter(IReadOnlySet<int>? hiddenRows)
    {
        if (Viewport.Sheet is { } sheet) ApplyRowFilter(sheet, hiddenRows);
    }

    public void ApplyRowFilter(Worksheet sheet, IReadOnlySet<int>? hiddenRows)
    {
        Viewport.ApplyRowFilter(sheet, hiddenRows);
        InvalidateVisual();
    }

    public void FreezePanes(int rows, int columns)
    {
        Viewport.FreezePanes(rows, columns);
        InvalidateVisual();
    }

    public void SplitPanes(int rows, int columns)
    {
        Viewport.SplitPanes(rows, columns);
        InvalidateVisual();
    }

    public VisibleRange VisibleCells() => Viewport.VisibleCells();

    public void EnsureVisible(CellAddress address)
    {
        Viewport.EnsureVisible(address);
        InvalidateVisual();
    }

    public const string CellMenu = "cell";

    public const string ObjectMenu = "sheetobject";

    public Rect ScreenBoundsOf(PlacedObject placed)
    {
        ArgumentNullException.ThrowIfNull(placed);
        return Viewport.ToScreen(Viewport.BoundsOf(placed));
    }

    public ShapeSurroundings ShapeTextBackdrop => _theme.Backdrop();

    public PlacedObject? SelectedObject => _parts.Objects.Last;

    public IReadOnlyList<PlacedObject> SelectedObjects => _parts.Objects.Items;

    public void SelectObject(PlacedObject? placed) => _parts.Objects.Select(placed);

    public void ToggleObject(PlacedObject placed) => _parts.Objects.Toggle(placed);

    public void SelectObjects(IEnumerable<PlacedObject> objects) => _parts.Objects.SelectMany(objects);

    private Point? _menuPoint;

    public SheetSpellingHit? SpellingUnderMenu()
    {
        var point = _menuPoint;
        _menuPoint = null;
        return point is { } at ? Options.SpellingSpans.At(at) : null;
    }

    public override void Render(DrawingContext context)
    {
        Painted?.Invoke(this, EventArgs.Empty);
        Viewport.ApplyFrozenPanes();
        Options.SpellingSpans.Clear();
        using var scale = context.PushTransform(Matrix.CreateScale(Viewport.Zoom, Viewport.Zoom));
        using var mirror = Viewport.PushMirror(context);

        var foreground = Themed(Palette.Keys.TextPrimary, Brushes.Black);
        var lineBrush = Themed(Palette.Keys.Border, Brushes.LightGray);
        var headerBrush = Themed(Palette.Keys.SurfaceSunken, Brushes.WhiteSmoke);
        var surfaceBrush = Themed(Palette.Keys.Surface, Brushes.White);
        var accent = _theme.Accent;
        var surface = Viewport.Surface;
        var geometry = Viewport.Geometry;

        context.FillRectangle(surfaceBrush, new Rect(surface));

        var gridWidth = surface.Width - geometry.RowHeaderWidth;
        var gridHeight = surface.Height - geometry.ColumnHeaderHeight;
        if (gridWidth <= 0 || gridHeight <= 0) return;

        var visible = geometry.VisibleCells(Viewport.Scroll.X, Viewport.Scroll.Y, gridWidth, gridHeight);

        _parts.Headers.Paint(context, visible, headerBrush, foreground, lineBrush, accent);

        using (context.PushClip(Viewport.ScrollableArea()))
            _parts.Cells.Paint(context, visible, foreground, lineBrush);

        _parts.Cells.PaintFrozenPanes(context, visible, foreground, lineBrush);

        using (context.PushClip(Viewport.GridArea()))
        {
            _parts.Overlay.PaintViewAids(context, visible, lineBrush, foreground);
            if (FindHighlights is { } highlights)
                _parts.Overlay.PaintFound(context, visible, highlights.Found(_engine.Workbook, Viewport.SheetIndex));
        }

        if (!_parts.Options.PickingReference) PaintSelection(context, visible, accent);

        using (context.PushClip(Viewport.GridArea()))
        {
            _parts.ObjectsPainter.PaintObjects(context, _parts.Pointer.Gesture);
            _parts.ObjectsPainter.PaintFreeformOverlay(context, _parts.Pointer.Gesture);
            _parts.Notes.PaintNotes(context);
            _parts.Overlay.PaintTraceArrows(context);
        }

        if (_parts.Options.PickingReference) PaintSelection(context, visible, accent);
        _parts.Overlay.PaintChoiceButton(context);
    }

    private void PaintSelection(DrawingContext context, VisibleRange visible, IBrush accent)
    {
        _parts.Overlay.PaintSelection(context, visible, accent, _parts.Pointer.Gesture);
        if (CopyMarquee?.RangeOn(_engine.Workbook, Viewport.SheetIndex) is { } copied)
            _parts.Overlay.PaintCopyFrame(context, copied, accent);
    }

    protected override void OnDoubleTapped(TappedEventArgs e)
    {
        base.OnDoubleTapped(e);
        _parts.Keyboard.DoubleTapped(e, e.GetPosition(this));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();

        var right = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
        if (right) _menuPoint = Local(e);
        _parts.Pointer.Press(Local(e), e, right);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _parts.Pointer.Move(Local(e), e.KeyModifiers);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _parts.Pointer.Release(e.Timestamp);
        e.Pointer.Capture(null);
        if (e.InitialPressMouseButton == MouseButton.Left) PointerSelectionEnded?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        var zoomModifier = PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary;

        if (e.KeyModifiers.HasFlag(zoomModifier))
        {
            Zoom = Math.Round(Zoom + (e.Delta.Y > 0 ? 0.1 : -0.1), 2);
            e.Handled = true;
            return;
        }

        if (_parts.Pointer.Wheel(Local(e), e.Delta))
        {
            e.Handled = true;
            return;
        }

        var delta = WheelDelta(e.Delta, e.KeyModifiers);
        if (!(Geometry.PanesAreSplit && Viewport.ScrollPane(Local(e), delta))) Viewport.ScrollBy(delta);

        InvalidateVisual();
        e.Handled = true;
    }

    internal static Vector WheelDelta(Vector delta, KeyModifiers modifiers) =>
        modifiers.HasFlag(KeyModifiers.Shift) && delta.X == 0 ? new Vector(delta.Y, 0) : delta;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!_parts.Keyboard.KeyDown(e)) base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        _parts.Keyboard.TextInput(e);
    }

    private Point Local(PointerEventArgs e) => Viewport.ToLocal(e.GetPosition(this));

    void IGridSurface.Invalidate() => InvalidateVisual();

    void IGridSurface.Capture(IPointer pointer) => pointer.Capture(this);

    void IGridSurface.ShowCursor(Cursor cursor) => Cursor = cursor;

    void IGridSurface.ShowTip(string? text, Rect? beside) => _parts.LinkTips.Show(this, text, beside);

    public event EventHandler<CellAddress>? EditRequested { add => Events.EditRequested += value; remove => Events.EditRequested -= value; }

    public event EventHandler<string>? TypingStarted { add => Events.TypingStarted += value; remove => Events.TypingStarted -= value; }

    public event EventHandler<CellAddress>? ChoicesRequested { add => Events.ChoicesRequested += value; remove => Events.ChoicesRequested -= value; }

    public event EventHandler<FillRequest>? FillRequested { add => Events.FillRequested += value; remove => Events.FillRequested -= value; }

    public event EventHandler<FilterButtonRequest>? FilterRequested { add => Events.FilterRequested += value; remove => Events.FilterRequested -= value; }

    public event EventHandler? ReferenceCommitRequested { add => Events.ReferenceCommitRequested += value; remove => Events.ReferenceCommitRequested -= value; }

    public event EventHandler? ReferenceCancelRequested { add => Events.ReferenceCancelRequested += value; remove => Events.ReferenceCancelRequested -= value; }

    public event EventHandler<string>? ContextMenuRequested { add => Events.ContextMenuRequested += value; remove => Events.ContextMenuRequested -= value; }

    public event EventHandler<ObjectActivation>? ObjectActivated { add => Events.ObjectActivated += value; remove => Events.ObjectActivated -= value; }

    public event EventHandler<string>? ObjectLinkFollowed { add => Events.ObjectLinkFollowed += value; remove => Events.ObjectLinkFollowed -= value; }

    public event EventHandler<ShapeTextRequest>? ShapeTextRequested { add => Events.ShapeTextRequested += value; remove => Events.ShapeTextRequested -= value; }

    public event EventHandler<PlacedObject?>? SelectedObjectChanged { add => Events.SelectedObjectChanged += value; remove => Events.SelectedObjectChanged -= value; }

    public event EventHandler<SlicerRequest>? SlicerRequested { add => Events.SlicerRequested += value; remove => Events.SlicerRequested -= value; }

    public event EventHandler<FormControlInteractionEventArgs>? FormControlChanged { add => Events.FormControlChanged += value; remove => Events.FormControlChanged -= value; }

    public event EventHandler<FreeformCompletedEventArgs>? FreeformCompleted { add => Events.FreeformCompleted += value; remove => Events.FreeformCompleted -= value; }

    public event EventHandler<FreeformEditedEventArgs>? FreeformEdited { add => Events.FreeformEdited += value; remove => Events.FreeformEdited -= value; }

    public event EventHandler<ShapeAdjustedEventArgs>? ShapeAdjusted { add => Events.ShapeAdjusted += value; remove => Events.ShapeAdjusted -= value; }

    public event EventHandler<IReadOnlyList<ObjectChange>>? ObjectChangeRequested { add => Events.ObjectChangeRequested += value; remove => Events.ObjectChangeRequested -= value; }

    public event EventHandler<CellRange>? ClearRequested { add => Events.ClearRequested += value; remove => Events.ClearRequested -= value; }

    public event EventHandler<IReadOnlyList<PlacedObject>>? ObjectsDeleteRequested { add => Events.ObjectsDeleteRequested += value; remove => Events.ObjectsDeleteRequested -= value; }

    public event EventHandler<ResizeRequest>? ResizeRequested { add => Events.ResizeRequested += value; remove => Events.ResizeRequested -= value; }

    public event EventHandler<NoteBoxChange>? NoteBoxChanged { add => Events.NoteBoxChanged += value; remove => Events.NoteBoxChanged -= value; }

    public event EventHandler<CellAddress>? NoteEditRequested { add => Events.NoteEditRequested += value; remove => Events.NoteEditRequested -= value; }

    public event EventHandler<PageBreakMove>? PageBreakMoved { add => Events.PageBreakMoved += value; remove => Events.PageBreakMoved -= value; }

    public event EventHandler<PrintAreaResize>? PrintAreaResized { add => Events.PrintAreaResized += value; remove => Events.PrintAreaResized -= value; }

    public event EventHandler<Outline.OutlineButton>? OutlineRequested { add => Events.OutlineRequested += value; remove => Events.OutlineRequested -= value; }

    public sealed record FilterButtonRequest(int Column, Rect Anchor);

    public sealed record FillRequest(CellRange Source, CellRange Target)
    {
        public Engine.Operations.FillMode Mode { get; init; }

        public bool Toggled { get; init; }
    }

    public event EventHandler? Painted;

    public bool Mirrored => Viewport.Mirrored;

    public Vector ScrollLimit => Viewport.ScrollLimit;

    public Vector ScrollStep => Viewport.ScrollStep;

    public Size ScrollPage => Viewport.ScrollableArea().Size;

    public Vector SnappedToCells(Vector position) => Viewport.SnappedToCells(position);

    public Vector ScrollPosition
    {
        get => Viewport.Scroll;
        set
        {
            Viewport.ScrollTo(value);
            InvalidateVisual();
        }
    }

    public CellAddress TopLeftCell => new(
        Math.Max(Geometry.RowAt(Viewport.Scroll.Y + Geometry.FrozenHeight), Geometry.FrozenRows),
        Math.Max(Geometry.ColumnAt(Viewport.Scroll.X + Geometry.FrozenWidth), Geometry.FrozenColumns));

    public void ScrollToCell(CellAddress cell) => ScrollPosition = new Vector(
        Math.Max(Geometry.ColumnOffset(cell.Column) - Geometry.FrozenWidth, 0),
        Math.Max(Geometry.RowOffset(cell.Row) - Geometry.FrozenHeight, 0));

    public event EventHandler? ViewportMoved { add => Viewport.Moved += value; remove => Viewport.Moved -= value; }

    public CellAddress? CellAtPointer(Point point) => Viewport.CellAt(Viewport.ToLocal(point));

    public Rect CellBounds(CellAddress address) => Viewport.ToScreen(Viewport.MergedRect(address));

    public Rect? NoteBounds(CellAddress address) =>
        _parts.Notes.ShownNotes().Where(note => note.Address == address).Select(note => (Rect?)Viewport.ToScreen(note.Bounds)).FirstOrDefault();

    public sealed record ObjectChange(
        PlacedObject Object, CellAddress Anchor, Twip OffsetX, Twip OffsetY,
        DocumentSize Size, double? RotationDegrees);

    public sealed record ResizeRequest(bool IsColumn, int Index, Twip? Before, Twip After);

    public sealed record NoteBoxChange(CellAddress Address, CommentBox? Before, CommentBox After);

    public sealed record PageBreakMove(bool IsRow, int From, int To, bool Manual = true);

    public enum PrintAreaSide { Top, Bottom, Left, Right }

    public sealed record PrintAreaEdge(int AreaIndex, CellRange Area, PrintAreaSide Side)
    {
        public bool IsRow => Side is PrintAreaSide.Top or PrintAreaSide.Bottom;

        public int Boundary => Side switch
        {
            PrintAreaSide.Top => Area.Start.Row,
            PrintAreaSide.Bottom => Area.End.Row + 1,
            PrintAreaSide.Left => Area.Start.Column,
            _ => Area.End.Column + 1,
        };
    }

    public sealed record PrintAreaResize(PrintAreaEdge Edge, int To)
    {
        public CellRange? Resized()
        {
            var (start, end) = (Edge.Area.Start, Edge.Area.End);
            var (top, bottom, left, right) = Edge.Side switch
            {
                PrintAreaSide.Top => (To, end.Row, start.Column, end.Column),
                PrintAreaSide.Bottom => (start.Row, To - 1, start.Column, end.Column),
                PrintAreaSide.Left => (start.Row, end.Row, To, end.Column),
                _ => (start.Row, end.Row, start.Column, To - 1),
            };
            if (top < 0 || left < 0 || bottom < top || right < left) return null;
            return new CellRange(new CellAddress(top, left), new CellAddress(bottom, right));
        }
    }

    public enum GridPart { Corner, RowHeader, ColumnHeader, Cell }

    public readonly record struct GridHit(GridPart Part, int Row, int Column)
    {
        public CellAddress? Address => Part == GridPart.Cell ? new CellAddress(Row, Column) : null;
    }
}
