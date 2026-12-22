using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using PulseOffice.Document.Forms;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Drawing;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerView : UserControl, PulseOffice.Shell.IDocumentViewRelease, IShellViewOptions, IPendingEditsOwner, PulseOffice.UI.Controls.Services.IDocumentFocusTarget, PulseOffice.UI.Controls.Services.IDropPointTarget, PulseOffice.UI.Controls.Navigation.IDocumentRegions, PulseOffice.Shell.IActiveContextClaim
{
    public void CommitPendingEdits()
    {
        _editing.CommitEditor();
        _editing.CommitFormulaBar();
    }

    private readonly Workbook _workbook;
    private readonly CalculationEngine _engine;

    public CalculationEngine Engine => _engine;
    private readonly IStatusBarService _status;
    private readonly IContextMenuFactory? _contextMenus;
    private readonly IContextMenuKey _menuKey;

    private readonly SheetSelection _selection = new();
    private readonly SheetGridView _grid;
    private readonly ITextCatalog _texts;

    private readonly SheetTabStrip _sheetTabs;
    private readonly SheetTabSurface _tabSurface;

    private readonly LedgerStatusSegments _segments;
    private readonly Canvas _overlay;
    private readonly List<(Action Link, Action Unlink)> _globalLinks = [];

    private readonly LedgerCellWriter _writer;
    private readonly LedgerSpellingChoices _spelling;
    private readonly LedgerCellEditing _editing;
    private readonly LedgerCellChoices _choices;
    private readonly LedgerViewLayout _layout;
    private readonly LedgerObjectEditing _objects;
    private readonly LedgerSheetEvents _sheetEvents;
    private readonly LedgerCellOperations _operations;
    private readonly LedgerFillOptions _fillOptions;
    private readonly LedgerShapeTextSession _shapeText;

    public PulseOffice.UI.Controls.Text.ITextBoxPrimarySelection? PrimarySelection
    {
        init
        {
            if (value is null) return;
            value.Attach(_editing.CellEditor);
            _shapeText.Editor.Attach(value);
        }
    }

    private readonly IActiveSheetContext _sheetContext;
    private readonly IDocumentWorkspace _workspace;

    private readonly PulseOffice.Document.Commands.UndoStack _history;

    public Engine.Operations.ISheetFill Fill
    {
        get => _operations.Fill;
        init => _operations.Fill = value;
    }

    public IOptionGroups OptionGroups
    {
        get => _objects.OptionGroups;
        init => _objects.OptionGroups = value;
    }

    public PulseOffice.UI.Controls.Links.ILinkFollower? Links { get; init; }

    public PulseOffice.UI.Controls.Formatting.IChartPartFocus? ChartParts { get; init; }


    public ISheetCopyMarquee? CopyMarquee
    {
        get => _grid.CopyMarquee;
        init => _grid.CopyMarquee = value;
    }

    public ILedgerFindHighlights? FindHighlights
    {
        get => _grid.FindHighlights;
        init => _grid.FindHighlights = value;
    }

    public ICellLinkClicking CellLinks
    {
        get => _grid.CellLinks;
        init => _grid.CellLinks = value;
    }

    public LedgerViewParts.IStatusAggregates StatusAggregates
    {
        get => _segments.Aggregates;
        init => _segments.Aggregates = value;
    }

    public ICellEnterMove EnterMove
    {
        get => _grid.EnterMove;
        init => _grid.EnterMove = value;
    }

    public bool GoToPlace(string place)
    {
        var reference = place.TrimStart('#');
        if (reference.Length == 0) return false;
        if (_editing.GoTo(reference)) return true;
        var dot = reference.LastIndexOf('.');
        return dot > 0 && !reference.Contains('!', StringComparison.Ordinal) && _editing.GoTo(reference[..dot] + "!" + reference[(dot + 1)..]);
    }

    public INameBoxResolver NameBox
    {
        get => _editing.Resolver;
        init => _editing.Resolver = value;
    }

    public Engine.Operations.IReferenceCycler References
    {
        get => _editing.References;
        init => _editing.References = value;
    }

    public Engine.Localization.IFormulaLocalization? Formulas
    {
        get => _writer.Formulas;
        init
        {
            _writer.Formulas = value;
            _grid.FormulaText = formula => value?.ToDisplay(formula, _writer.Language) ?? formula;
        }
    }

    public required Engine.Operations.ICellEditText EditTexts
    {
        get => _writer.EditTexts;
        init => _writer.EditTexts = value;
    }

    public IValidationAlertPrompt? ValidationAlerts
    {
        get => _writer.Alerts;
        set => _writer.Alerts = value;
    }

    public required Engine.Operations.ICellInputRecognizer Inputs
    {
        get => _writer.Inputs;
        init => _writer.Inputs = value;
    }

    public PulseOffice.UI.Controls.Lists.IChoiceListPopup Choices
    {
        get => _choices.Choices;
        init => _choices.Choices = value;
    }

    public IFormEventRunner? FormEvents
    {
        get => _objects.FormEvents;
        set => _objects.FormEvents = value;
    }

    public ICommandRecorder? Recorder
    {
        get => _writer.Recorder;
        set => _writer.Recorder = value;
    }

    public ISheetEventRunner? SheetEvents
    {
        get => _sheetEvents.Runner;
        set => _sheetEvents.Runner = value;
    }

    public IRibbonStateNotifier? RibbonState { get; init; }

    public LedgerFormFocus? FormFocus { init => value?.Start(_workbook, _grid); }

    public IPivotPageChoices? PivotPages { init => _choices.PivotPages = value; }

    public PulseOffice.UI.Controls.Spelling.ISpellingMenu? SpellingMenu { get => _spelling.Menu; init => _spelling.Menu = value; }

    public PulseOffice.Sheets.Formatting.IRowAutoHeight? RowHeights
    {
        get => _rowHeights;
        init
        {
            _rowHeights = value;
            _rowTracker = value is null ? null : new PulseOffice.Sheets.Formatting.RowAutoHeightTracker(value);
            _rowTracker?.Attach(_workbook);
        }
    }

    private readonly PulseOffice.Sheets.Formatting.IRowAutoHeight? _rowHeights;
    private readonly PulseOffice.Sheets.Formatting.RowAutoHeightTracker? _rowTracker;

    public LedgerView(
        Workbook workbook, CalculationEngine engine, ICellPresenter presenter,
        ConditionalFormattingEvaluator conditional,
        IActiveSheetContext sheetContext, IDocumentWorkspace workspace,
        PulseOffice.Document.Commands.UndoStack history, IStatusBarService status,
        ITextCatalog texts, Engine.Operations.IDataValidator? validator = null,
        IContextMenuFactory? contextMenus = null, IFormDesignMode? design = null,
        IDrawingToolState? tools = null, ISheetSpelling? spelling = null,
        Text.Spelling.IAutoCorrect? autoCorrect = null,
        Text.Spelling.IAutoCorrectSettings? autoCorrectSettings = null,
        Engine.Operations.IAutoInput? autoInput = null,
        ISheetConnectors? connectors = null,
        IFormControlBinding? formBinding = null,
        ShapeText.IShapeTextCellStyle? shapeTextStyle = null,
        Drawing.Shapes.IShapeTextEditing? shapeTextEditing = null,
        IContextMenuKey? menuKey = null,
        Drawing.Shapes.IShapeTextParagraphs? shapeParagraphs = null,
        PulseOffice.UI.Controls.Links.ILinkTips? linkTips = null,
        PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys? nudges = null)
    {
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(this, Avalonia.Automation.Peers.AutomationControlType.Pane);
        _menuKey = menuKey ?? new ContextMenuKey();
        _contextMenus = contextMenus;

        _history = history ?? throw new ArgumentNullException(nameof(history));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _sheetContext = sheetContext ?? throw new ArgumentNullException(nameof(sheetContext));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));

        _workbook = workbook ?? throw new ArgumentNullException(nameof(workbook));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _status = status ?? throw new ArgumentNullException(nameof(status));

        _history.Changed += OnHistoryChanged;

        var binding = formBinding ?? throw new ArgumentNullException(nameof(formBinding));
        _grid = new SheetGridView(_engine, presenter, conditional, _selection, formBinding: binding, linkTips: linkTips, nudges: nudges)
        {
            ChartRenderer = new PulseOffice.UI.Controls.Charts.ChartRenderer(_texts),
            SlicerRenderer = new PulseOffice.UI.Controls.Slicers.SlicerRenderer(_texts),
            ChartData = new Engine.Operations.ChartDataExtractor(new LocalizedSeriesNames(_texts), new Engine.Operations.PresentedChartCellText(presenter)),
            PageLabelFormat = _texts["ledger.pageBreaks.page"],
        };
        Avalonia.Automation.AutomationProperties.SetName(_grid, _texts["a11y.sheetGrid"]);

        _overlay = new Canvas { IsHitTestVisible = false, ClipToBounds = true };

        _sheetEvents = new LedgerSheetEvents(_workbook, _engine, () => _grid.SheetIndex,
            action => Avalonia.Threading.Dispatcher.UIThread.Post(action, Avalonia.Threading.DispatcherPriority.Background));
        _globalLinks.Add((_sheetEvents.Link, _sheetEvents.Unlink));

        _writer = new LedgerCellWriter(_workbook, _engine, _history, _status, _texts, _workspace, _grid,
            validator, autoCorrect, autoCorrectSettings, spelling);
        _spelling = new LedgerSpellingChoices(_workbook, _grid, _selection, _writer, contextMenus, texts);
        _editing = new LedgerCellEditing(_workbook, _engine, _grid, _selection, _overlay, _status, _texts, _writer,
            autoInput ?? throw new ArgumentNullException(nameof(autoInput)));
        _choices = new LedgerCellChoices(_workbook, _engine, _grid, _selection, _texts, _writer, validator, autoInput, () => { if (_editing.IsEditing) _editing.CommitEditor(); });
        _objects = new LedgerObjectEditing(_workbook, _grid, _history, _status, _texts,
            connectors ?? new SheetConnectors(), binding, _writer);
        _operations = new LedgerCellOperations(_workbook, _engine, _grid, _selection, _history, _status, _texts, _writer, new Outline.OutlineGutter());
        _fillOptions = new LedgerFillOptions(_grid, _operations, _texts, new PulseOffice.UI.Icons.IconCatalog());
        _fillOptions.FillToRequested += (_, _) => FillToRequested?.Invoke(this, EventArgs.Empty);
        var textEditing = shapeTextEditing ?? new Drawing.Shapes.ShapeTextEditing();
        _shapeText = new LedgerShapeTextSession(_workbook, _grid, _overlay, this, _texts,
            shapeTextStyle ?? new ShapeText.ShapeTextCellStyle(textEditing), textEditing,
            _writer, _editing, _objects, shapeParagraphs ?? new Drawing.Shapes.ShapeTextParagraphs());

        _writer.SelectionStale += (_, _) => OnSelectionChanged();
        _writer.RetryRequested += (_, retry) => RetryEntry(retry);
        _editing.SelectionStale += (_, _) => OnSelectionChanged();
        _choices.SelectionStale += (_, _) => OnSelectionChanged();
        _editing.SheetRequested += (_, index) => SelectSheet(index);
        _operations.SelectionStale += (_, _) => OnSelectionChanged();
        _shapeText.SelectionStale += (_, _) => OnSelectionChanged();
        _shapeText.PendingChanged += (_, _) => RibbonState?.Notify();
        _editing.CellEditor.AddHandler(ContextRequestedEvent, (_, args) => _spelling.OpenEditorSpelling(_editing.CellEditor, args,
            paragraph => _grid.Spelling?.ScopeOf(_workbook.Sheets[_grid.SheetIndex], _selection.Active) ?? string.Empty), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _shapeText.Editor.Box.AddHandler(ContextRequestedEvent, (_, args) => _spelling.OpenEditorSpelling(_shapeText.Editor.Box, args,
            paragraph => "ledger-shape:" + _shapeText.Editor.EditingId + ":" + paragraph), Avalonia.Interactivity.RoutingStrategies.Tunnel);

        _sheetTabs = new SheetTabStrip()
        {
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsVisible = _workbook.ShowSheetTabs,
        }.Sized(SheetTabStrip.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));

        _tabSurface = new SheetTabSurface(_sheetTabs, new PulseOffice.UI.Controls.Tabs.TabOverlays());
        _sheetTabs.SheetChosen += (_, index) => SelectSheet(index);
        _sheetTabs.RenameRequested += (_, index) =>
        {
            SelectSheet(index);
            if (_referencePick is not null) return;
            SheetRenameRequested?.Invoke(this, EventArgs.Empty);
        };

        _sheetTabs.MenuRequested += (_, _) => ShowContextMenu("sheet");
        _sheetTabs.MoveRequested += (_, move) => MoveSheetByDrag(move.From, move.To);
        _sheetTabs.AddHandler(KeyDownEvent, (_, args) =>
        {
            if (!_menuKey.Matches(args)) return;
            args.Handled = true;
            ShowContextMenu("sheet", new Rect(_sheetTabs.Bounds.Width / 2, 0, 1, _sheetTabs.Bounds.Height));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        _segments = new LedgerStatusSegments(_status, _texts, _selection, new SelectionSummary(), _engine, new LedgerViewParts.FixedStatusAggregates(), this);
        AddHandler(KeyUpEvent, (_, _) => _segments.ShowMode(_editing.Mode), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, (_, _) => _segments.ShowMode(_editing.Mode), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);

        _overlay.Children.Add(_editing.CellEditor);
        _overlay.Children.Add(_editing.AnnotatedRange);
        _overlay.Children.Add(_shapeText.Editor);
        _choices.Attach(this, _overlay);

        _grid.ZoomChanged += (_, zoom) => ShowZoom(zoom);
        _grid.ApplySheetView();
        ShowZoom(_grid.Zoom);

        _grid.ErrorTips = new GridParts.CellErrorTips(_texts);
        _layout = new LedgerViewLayout(_texts, new PulseOffice.UI.Icons.IconCatalog());
        _layout.ExpansionChosen += expanded =>
        {
            if (_formulaBarPreference is { } preference) preference.Expanded = expanded;
        };
        Content = _layout.Build(_editing.NameBox, _editing.FormulaBox, _sheetTabs, _grid, _overlay);

        _selection.Changed += (_, _) =>
        {
            _fillOptions.Hide();
            if (_editing.TryPoint(_selection.Range)) return;
            if (_editing.IsEditing) _editing.CommitEditor();
            _editing.CommitFormulaBar();
            OnSelectionChanged();
            PublishSelectionContext();
            _sheetContext.NotifySelectionChanged(this);
            _referencePick?.SelectionChanged();
            _sheetEvents.Raise(SheetEventKind.SelectionChanged, _selection.Active);
        };

        _grid.ReferenceCommitRequested += (_, _) => _referencePick?.Commit();
        _grid.ReferenceCancelRequested += (_, _) => _referencePick?.Cancel();

        _grid.FillRequested += (_, request) => _operations.ApplyFill(request);
        _grid.ClearRequested += (_, range) => _operations.ClearContents(range);
        _grid.ObjectsDeleteRequested += (_, objects) => _objects.DeleteObjects(objects);
        _grid.ResizeRequested += (_, request) => _operations.ApplyResize(request);
        _grid.NoteBoxChanged += (_, change) => _operations.ApplyNoteBox(change);
        _grid.PageBreakMoved += (_, move) => _operations.ApplyPageBreakMove(move);
        _grid.OutlineRequested += (_, button) => _operations.ApplyOutline(button);
        _grid.FormControlChanged += (_, change) => _objects.ApplyFormControl(change);
        _grid.FreeformCompleted += (_, completed) => _objects.InsertFreeform(completed);
        _grid.FreeformEdited += (_, edited) => _objects.ApplyFreeform(edited);
        _grid.ShapeAdjusted += (_, adjusted) => _objects.ApplyAdjustment(adjusted);

        if (design is not null)
        {
            _grid.DesignMode = design.IsDesigning;
            EventHandler handler = (_, _) => _grid.DesignMode = design.IsDesigning;
            _globalLinks.Add((() => { design.Changed += handler; _grid.DesignMode = design.IsDesigning; }, () => design.Changed -= handler));
        }

        if (tools is not null)
        {
            _grid.Tools = tools;
            EventHandler handler = (_, _) => _grid.Refresh();
            _globalLinks.Add((() => tools.Changed += handler, () => tools.Changed -= handler));
        }

        _grid.Spelling = spelling;
        _grid.ObjectChangeRequested += (_, changes) => _objects.ApplyObjectChanges(changes);
        _grid.ContextMenuRequested += (_, root) =>
        {
            if (root == SheetGridView.CellMenu) _sheetEvents.Raise(SheetEventKind.RightClicked, _selection.Active);
            var hit = _grid.SpellingUnderMenu();
            ShowContextMenu(root, leading: root == SheetGridView.CellMenu ? _spelling.ForCell(hit?.Address ?? _selection.Active, hit?.Word.Start) : []);
        };
        _grid.AddHandler(DoubleTappedEvent, (_, _) =>
        {
            if (!_grid.DesignMode) _sheetEvents.Raise(SheetEventKind.DoubleClicked, _selection.Active);
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        _grid.FilterRequested += (_, request) => FilterMenuRequested?.Invoke(this, new FilterMenuRequest(request.Column, _grid, request.Anchor));
        _grid.ObjectActivated += (_, activation) =>
        {
            if (activation.Placed.Content is PulseOffice.Charts.ChartDefinition chart && activation.At is { } tap)
                ChartParts?.Point(chart, _grid.ChartData.Extract(_workbook, chart, visibleOnly: true), _grid.ScreenBoundsOf(activation.Placed), tap);
            ObjectEditRequested?.Invoke(this, EventArgs.Empty);
        };
        _grid.ObjectLinkFollowed += (_, link) => Links?.Follow(link, GoToPlace);
        _grid.NoteEditRequested += (_, address) =>
        {
            _selection.MoveTo(address);
            CommentEditRequested?.Invoke(this, EventArgs.Empty);
        };

        _grid.SelectedObjectChanged += (_, placed) => _workspace.UpdateContext(this, context => context with
        {
            Selection = CurrentSelectionKind(),
            SelectedObject = placed?.Id,
            State = _objects.ObjectFacts(context.State, placed),
        });
        var chartTables = new Engine.Operations.ChartTableLossWatch(_workbook);
        chartTables.TablesLost += (_, lost) => _status.Report(
            _texts.Format("status.chart.tableMissing", string.Join(", ", lost.Tables)), NotificationSeverity.Warning);
        _chartTables = chartTables;
        _history.Changed += OnHistoryCheckCharts;
        chartTables.AnnounceStanding();
        _grid.EditRequested += (_, _) => _editing.BeginEdit(replaceContent: null);
        _grid.AddHandler(KeyDownEvent, (_, args) =>
        {
            if (!_menuKey.Matches(args)) return;
            args.Handled = true;
            if (_grid.SelectedObject is { } placed) ShowContextMenu(SheetGridView.ObjectMenu, _grid.ScreenBoundsOf(placed));
            else ShowContextMenu(SheetGridView.CellMenu, _grid.ActiveCellBounds(), _spelling.ForCell(_selection.Active, null));
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _grid.TypingStarted += (_, text) => _editing.BeginEdit(replaceContent: text);
        _grid.ShapeTextRequested += (_, request) => _shapeText.Begin(request);
        _grid.SelectedObjectChanged += (_, _) => _shapeText.FollowSelectedObject();

        _grid.SheetIndex = _workbook.ActiveSheetIndex();
        BuildSheetTabs();
        OnSelectionChanged();
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);

        foreach (var (link, _) in _globalLinks) link();
        _sheetContext.Attach(this, CurrentTarget());

        PublishSelectionContext();
    }

    public void ClaimActiveContext()
    {
        if (IsLoaded) _sheetContext.Attach(this, CurrentTarget());
    }

    protected override void OnUnloaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        foreach (var (_, unlink) in _globalLinks) unlink();
        _sheetContext.Detach(this, _workbook);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _texts.LanguageChanged += OnLanguageChanged;
        if (_shownLanguage is { } shown && shown != _texts.Language) OnLanguageChanged(this, EventArgs.Empty);
        else
        {
            ShowStatus();
            if (_editing.IsIdle) OnSelectionChanged();
        }
        _shownLanguage = _texts.Language;
    }

    private PulseOffice.Localization.UiLanguage? _shownLanguage;

    private Engine.Operations.ChartTableLossWatch? _chartTables;

    public bool IsSharedModelReleased { get; private set; }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        RefreshEverything();
        if (_publishedKind is { } published && CurrentSelectionKind() != published) PublishSelectionContext();
    }

    private SelectionKind? _publishedKind;

    private void OnHistoryCheckCharts(object? sender, EventArgs e) => _chartTables?.Check();

    public void ReleaseSharedModel()
    {
        _history.Changed -= OnHistoryChanged;
        _history.Changed -= OnHistoryCheckCharts;
        _segments.Hide();
        IsSharedModelReleased = true;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _texts.LanguageChanged -= OnLanguageChanged;
        _segments.Hide();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _shownLanguage = _texts.Language;
        _layout.FollowLanguage();
        ShowStatus();
        if (_editing.IsIdle) OnSelectionChanged();
        else _editing.FollowLanguage();
    }

    private void ShowStatus()
    {
        var sheet = _grid.SheetIndex >= 0 && _grid.SheetIndex < _workbook.Sheets.Count ? _workbook.Sheets[_grid.SheetIndex] : null;
        _segments.Show(sheet);
        _editing.ApplyZoom(_grid.Zoom);
    }

    private void ShowZoom(double zoom)
    {
        _editing.ApplyZoom(zoom);
        RibbonState?.Notify();
    }

    public void ShowGroupedSheets(IReadOnlySet<int> sheets) => _sheetTabs.Grouped = sheets;

    public event EventHandler? ObjectEditRequested;

    public event EventHandler<SlicerRequest>? SlicerRequested { add => _grid.SlicerRequested += value; remove => _grid.SlicerRequested -= value; }

    public event EventHandler<PlacedObject?>? SelectedObjectChanged { add => _grid.SelectedObjectChanged += value; remove => _grid.SelectedObjectChanged -= value; }

    public event EventHandler? CommentEditRequested;

    public event EventHandler? SheetRenameRequested;

    public event EventHandler? FillToRequested;

    public bool FillTo(CellAddress target) => _operations.FillTo(target);

    public CellRange SelectionRange => _selection.Range;

    public event EventHandler? PointerSelectionEnded
    {
        add => _grid.PointerSelectionEnded += value;
        remove => _grid.PointerSelectionEnded -= value;
    }

    public SheetTabSurface TabSurface => _tabSurface;

    public event EventHandler<FilterMenuRequest>? FilterMenuRequested;

    private void ShowContextMenu(string root, Rect? anchor = null, IReadOnlyList<ContextMenuChoice>? leading = null)
    {
        if (_contextMenus is null || _referencePick is not null) return;

        var host = root == "sheet" ? (Control)_sheetTabs : _grid;
        var opened = anchor is { } rect ? _contextMenus.OpenAt(root, host, rect, () => _grid.Focus(), leading) : _contextMenus.Open(root, host, null, leading);
        if (!opened) _status.Report(_texts["status.context.empty"]);
    }

    private void PublishSelectionContext()
    {
        var kind = CurrentSelectionKind();
        _publishedKind = kind;

        _workspace.UpdateContext(this, context => context with
        {
            Selection = kind,
            SelectedObject = _grid.SelectedObject?.Id,
            State = context.State | DocumentState.HasSelection,
        });

        RibbonState?.Notify();
    }

    public ILedgerSelectionKinds SelectionKinds { get; init; } = new LedgerSelectionKinds(new PulseOffice.UI.Controls.Objects.ObjectSelectionKinds());

    private SelectionKind CurrentSelectionKind() =>
        SelectionKinds.Of(_workbook, _grid.SheetIndex, _selection.Range, _grid.SelectedObject);

    private SheetTarget CurrentTarget() => new SheetTarget
        {
            Tabs = _tabSurface,
            Workbook = _workbook,
            SheetIndex = _grid.SheetIndex,
            History = _history,
            Engine = _engine,
            Selection = () => _workbook.Sheets[_grid.SheetIndex].Merges.Expand(_selection.Range),
            ActiveCell = () => _selection.Active,
            WriteSelection = range =>
            {
                _selection.MoveTo(range.Start);
                _selection.ExtendTo(range.End);
            },
            Reveal = _grid.EnsureVisible,
            VisibleCells = _grid.VisibleCells,
            EditShapeText = _shapeText.Begin,
            PlaceOf = placed => _grid.IsEffectivelyVisible ? new PulseOffice.UI.Controls.Formatting.ObjectPlace(_grid, _grid.ObjectBounds(placed)) : null,
            SelectionPlace = () => _grid.IsEffectivelyVisible ? new PulseOffice.UI.Controls.Formatting.ObjectPlace(_grid, _grid.CellBounds(_selection.Range.End)) : null,
            CommentAnchor = address => !_grid.IsEffectivelyVisible ? null
                : _grid.NoteBounds(address) is { } note ? new PulseOffice.UI.Controls.Review.CommentPlace(_grid, note)
                : new PulseOffice.UI.Controls.Review.CommentPlace(_grid, _grid.CellBounds(address)) { IsCommentBox = false },
            ReadViewOption = key => key switch
            {
                "formulas" => _grid.ShowFormulas,
                "gridLines" => _grid.ShowGridLines,
                "values" => _grid.HighlightValues,
                "rowColumnHighlight" => _grid.HighlightRowAndColumn,
                "hiddenMarkers" => _grid.ShowHiddenMarkers,
                "pageBreaks" => _grid.ShowPageBreaks,
                "snapToGrid" => _grid.SnapToGrid,

                _ => false,
            },
            WriteViewOption = (key, value) =>
            {
                switch (key)
                {
                    case "formulas": _grid.ShowFormulas = value; break;
                    case "gridLines": _grid.ShowGridLines = value; break;
                    case "values": _grid.HighlightValues = value; break;
                    case "rowColumnHighlight": _grid.HighlightRowAndColumn = value; break;
                    case "hiddenMarkers": _grid.ShowHiddenMarkers = value; break;
                    case "pageBreaks": _grid.ShowPageBreaks = value; break;
                    case "snapToGrid": _grid.SnapToGrid = value; break;
                }
            },
            Refresh = RefreshEverything,
            FreezePanes = (rows, columns) => _grid.FreezePanes(rows, columns),
            SplitPanes = (rows, columns) => _grid.SplitPanes(rows, columns),
            ReadPanesSplit = () => _grid.Geometry.PanesAreSplit,
            ApplyRowFilter = (sheet, hidden) => _grid.ApplyRowFilter(sheet, hidden),
            ReadZoom = () => _grid.Zoom,
            WriteZoom = zoom => _grid.Zoom = zoom,
            ReadSelectedObject = () => _grid.SelectedObject,
            ReadSelectedObjects = () => _grid.SelectedObjects,
            NudgeObjects = _grid.NudgeObjects,
            WriteSelectedObjects = objects => _grid.SelectObjects(objects),
            SelectSheet = index => SelectSheet(index),
            WriteSelectedObject = placed => _grid.SelectObject(placed),
            BeginReferencePick = BeginReferencePick,
            ShapeText = _shapeText.Facade(),
            FocusArea = _editing.FocusArea,
            InsertIntoEntry = _editing.InsertIntoEntry,
            EditEntry = _editing.EditEntry,
        };

    private ISheetReferencePickSink? _referencePick;

    private IDisposable BeginReferencePick(ISheetReferencePickSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);

        if (_editing.IsEditing) _editing.CommitEditor();
        _editing.CommitFormulaBar();

        _referencePick = sink;
        _grid.SelectObject(null);
        _grid.PickingReference = true;
        _editing.FormulaBox.IsEnabled = false;

        return new ReferencePickMode(() =>
        {
            if (!ReferenceEquals(_referencePick, sink)) return;

            _referencePick = null;
            _grid.PickingReference = false;
            _editing.FormulaBox.IsEnabled = true;
        });
    }

    private void MoveSheetByDrag(int from, int to)
    {
        if (_workbook.Protection.Structure)
        {
            _status.Report(_texts["status.protection.structure"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }
        if (from == to || to < 0 || to >= _workbook.Sheets.Count || !_workbook.MoveSheet(from, to)) return;
        var workbook = _workbook;
        _history.Push(new PulseOffice.Document.Commands.DelegateAction(
            _texts["history.sheet.move"], redo: () => workbook.MoveSheet(from, to), undo: () => workbook.MoveSheet(to, from)));
        BuildSheetTabs();
        SelectSheet(to);
    }

    private void BuildSheetTabs() => _sheetTabs.Show(_workbook.Sheets, _grid.SheetIndex);

    public bool FormulaBarVisible
    {
        get => _layout.FormulaBand?.IsVisible ?? true;
        set { if (_layout.FormulaBand is { } band) band.IsVisible = value; }
    }

    public bool FormulaBarExpanded
    {
        get => _layout.FormulaBarExpanded;
        set
        {
            _layout.SetFormulaBarExpanded(value);
            if (_formulaBarPreference is { } preference) preference.Expanded = value;
        }
    }

    private readonly IFormulaBarPreference? _formulaBarPreference;

    public IFormulaBarPreference? FormulaBarPreference
    {
        get => _formulaBarPreference;
        init
        {
            _formulaBarPreference = value;
            if (value is not null) _layout.SetFormulaBarExpanded(value.Expanded);
        }
    }

    public bool SheetTabsVisible
    {
        get => _sheetTabs.IsVisible;
        set
        {
            _sheetTabs.IsVisible = value;
            _workbook.ShowSheetTabs = value;
        }
    }

    public bool HeadersVisible
    {
        get => _grid.ShowHeaders;
        set => _grid.ShowHeaders = value;
    }

    private void RefreshEverything()
    {
        if (_grid.SheetIndex >= _workbook.Sheets.Count)
        {
            _grid.SheetIndex = Math.Max(0, _workbook.Sheets.Count - 1);
            _sheetContext.Attach(this, CurrentTarget());
        }

        BuildSheetTabs();
        _sheetTabs.IsVisible = _workbook.ShowSheetTabs;

        _rowTracker?.Flush();
        _operations.ApplyRequestedStyles();
        OnSelectionChanged();
        _grid.Refresh();
    }

    public void ShowSheet(Worksheet sheet) => SelectSheet(_workbook.IndexOf(sheet));

    private void SelectSheet(int index)
    {
        if (index < 0 || index >= _workbook.Sheets.Count) return;
        var pointing = index != _grid.SheetIndex && _editing.KeepEntryAcrossSheets();
        if (!pointing)
        {
            _editing.CommitEditor();
            _editing.CommitFormulaBar();
        }

        _fillOptions.Hide();
        _sheetEvents.SheetSwitched(_grid.SheetIndex, index);
        _grid.SheetIndex = index;
        _sheetTabs.Show(_workbook.Sheets, index);

        _sheetContext.Attach(this, CurrentTarget());
        OnSelectionChanged();
        PublishSelectionContext();
        _referencePick?.SelectionChanged();
        if (pointing) _editing.TryPoint(_selection.Range);
    }

    private void RetryEntry(LedgerViewParts.SheetCellRetry retry)
    {
        if (retry.Target.SheetIndex >= _workbook.Sheets.Count) return;
        if (_grid.SheetIndex != retry.Target.SheetIndex) SelectSheet(retry.Target.SheetIndex);
        _selection.MoveTo(retry.Target.Address);
        _editing.BeginEdit(retry.Text);
    }

    private void OnSelectionChanged()
    {
        var sheet = _workbook.Sheets[_grid.SheetIndex];
        _editing.ShowSelection(sheet);
        _choices.AnnounceInputMessage();
        _segments.UpdateSummary(sheet);
    }

    public void FocusDocument()
    {
        if (!_editing.FocusOpenEditor()) _grid.Focus();
    }

    public void AimDrop(Point point)
    {
        if (this.TranslatePoint(point, _grid) is { } local && _grid.CellAtPointer(local) is { } address) _selection.MoveTo(address);
    }

    public IReadOnlyList<PulseOffice.UI.Controls.Navigation.IWindowRegion> Regions =>
    [
        new PulseOffice.UI.Controls.Navigation.DelegateWindowRegion(
            () => _editing.NameBox.IsEffectivelyVisible,
            () => _editing.NameBox.IsKeyboardFocusWithin || _editing.FormulaBox.IsKeyboardFocusWithin,
            () =>
            {
                _editing.FocusArea(SheetInputArea.NameBox);
                return true;
            }),
        new PulseOffice.UI.Controls.Navigation.DelegateWindowRegion(
            () => _grid.IsEffectivelyVisible,
            () => _grid.IsKeyboardFocusWithin || _editing.CellEditor.IsKeyboardFocusWithin || _shapeText.Editor.IsKeyboardFocusWithin,
            () => _grid.Focus(NavigationMethod.Tab)),
        new PulseOffice.UI.Controls.Navigation.DelegateWindowRegion(
            () => _sheetTabs.IsEffectivelyVisible, () => _sheetTabs.IsKeyboardFocusWithin, _sheetTabs.FocusFromKeyboard),
    ];
}
