using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
using System;
using System.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed class DeckView : UserControl, PulseOffice.Shell.IDocumentViewRelease, PulseOffice.Shell.IPendingEditsOwner, PulseOffice.Shell.ILivePendingEdits, IDeckPendingCopy, PulseOffice.UI.Controls.Services.IDocumentFocusTarget, PulseOffice.UI.Controls.Navigation.IDocumentRegions, IDeckViewHost, PulseOffice.Shell.IActiveContextClaim, PulseOffice.UI.Controls.Services.IDropPointTarget
{
    private readonly DeckViewState _state;
    private readonly DeckCommentInPlace _comments;
    private readonly Presentation _deck;
    private readonly DeckActions _actions;
    private readonly ITextCatalog _texts;
    private UiLanguage? _shownLanguage;
    private readonly SlideView _canvas;
    private readonly OnionSkinSource _onion = new();
    private PulseOffice.Foundation.Units.DocumentPoint? _dropAim;
    private readonly DeckRulers _rulers;
    private readonly DeckViewOptions _options = new();
    private readonly DeckNotesSync _notes;

    private DeckNotesPane _notesPanel => _notes.Pane;
    private readonly Panel _modeHost = new();
    private readonly IActiveDeckContext _deckContext;
    private readonly DeckAnnouncer _announcer;
    private readonly IMasterFactory _masters;
    private readonly IDeckConnectors _connectors;
    private readonly DeckCurrentSlideKeeper _currentKeeper = new();
    private readonly IDeckDrawingState _drawing;
    private readonly PulseOffice.UI.Controls.Forms.IFormDesignMode? _design;
    private readonly PulseOffice.Document.Forms.IFormControlInteraction? _forms;
    private readonly PulseOffice.UI.Controls.Shortcuts.TypingChordGuard _chords = new();
    private readonly ControlAncestry _ancestry = new();

    private readonly DeckTextCorrection _correction;
    private readonly DeckAnimationPlayer _player;
    private readonly ISlideRenderer _slideRenderer;
    private Motion.StageTransitionPreview? _transitionPreview;
    private readonly DeckColorBar _colorBar;
    private readonly DeckProofing _proofing;
    private readonly DeckFilmstrip _filmstrip;
    private readonly DeckShapeTextEditing _shapes;
    private readonly DeckTextEditing _text;
    private readonly DeckStageNavigation _navigation;
    private readonly DeckCanvasMenus _menus;
    private readonly DeckCanvasEditing _canvasEditing;
    private readonly DeckStageKeys _stageKeys;
    private readonly DeckChromeChoice _chrome;
    private readonly DeckTableCellEditor _cellEditor;
    private readonly DeckTableEdges _tableEdges;
    private readonly DeckInspector _inspector;
    private readonly DeckModeViews _modes;
    private readonly DeckObjectInsertion _insertion;

    private Control? _railPanel;
    private Control? _normalLayout;

    private DeckColumns? _columns;

    private readonly IDeckPaneSizes _paneSizes;
    private IReadOnlyList<PulseOffice.UI.Controls.Navigation.IWindowRegion> _regions = [];
    private string? _lastEditedId;
    private bool _formsStarted;

    public PulseOffice.UI.Controls.Services.IRibbonStateNotifier? RibbonState { get; init; }

    public ObjectDialogs.IDeckObjectEditing? ObjectEditing { get; init; }
    public IDeckFileInsertion? FileInsertion { get; init; }

    public PulseOffice.UI.Controls.Formatting.IChartPartFocus? ChartParts { get; init; }

    public PulseOffice.Text.Spelling.Dictionaries.IDictionaryChanges? DictionaryChanges { get; init; }

    public PulseOffice.UI.Controls.Search.ITextFindHighlights? FindHighlights { get; init; }

    public PulseOffice.UI.Controls.Text.ITextBoxPrimarySelection? PrimarySelection
    {
        init
        {
            if (value is null) return;
            _shapes.Editor.Attach(value);
            _text.PrimarySelection = value;
        }
    }

    public IRichTextInsertion? RichInsertion { get; init; }

    public PulseOffice.Shell.ICommandRecorder? Recorder
    {
        init => _text.Recorder = value;
    }

    public PulseOffice.Presentations.UI.Motion.IDeckMotionEditors? MotionEditors
    {
        get => _motionEditors;
        init
        {
            _motionEditors = value;
            _inspector.BuildInspector();
        }
    }

    private readonly PulseOffice.Presentations.UI.Motion.IDeckMotionEditors? _motionEditors;

    public PulseOffice.Presentations.UI.Motion.TransitionEditor? TransitionPanelEditor => _inspector.TransitionPanelEditor;

    public PulseOffice.Presentations.UI.Motion.AnimationPane? AnimationPanelPane => _inspector.AnimationPanelPane;

    public DeckView(
        Presentation deck, DeckActions actions, ISlideRenderer renderer,
        IMasterFactory masters, IAnimationScheduler scheduler, ITextCatalog texts,
        PulseOffice.UI.Controls.Services.IContextMenuFactory contextMenus,
        IActiveDeckContext deckContext,
        IDeckConnectors connectors,
        IDeckDrawingState drawing,
        PulseOffice.UI.Controls.Objects.IRasterImageFiles images,
        ICanvasContextChooser contextChooser,
        PulseOffice.Text.Spelling.IAutoCorrect? autoCorrect = null,
        PulseOffice.Text.Spelling.IAutoCorrectSettings? autoCorrectSettings = null,
        IDeckSpelling? spelling = null,
        PulseOffice.Text.Spelling.IAutoSpellSettings? autoSpell = null,
        PulseOffice.Text.Spelling.IUserDictionary? userWords = null,
        PulseOffice.UI.Controls.Forms.IFormDesignMode? design = null,
        PulseOffice.Document.Forms.IFormControlInteraction? forms = null,
        PulseOffice.UI.Controls.Text.Editing.InlineEditingServices? editing = null,
        IRichTextFormatter? formatter = null,
        PulseOffice.UI.Controls.Zoom.IZoomLadder? zoomLadder = null,
        PulseOffice.UI.Controls.Text.Rich.ITextCaretGeometry? caretGeometry = null,
        ICaretWord? caretWord = null,
        PulseOffice.UI.Controls.Text.Rich.ITextFrameComposer? composer = null,
        PulseOffice.UI.Controls.Text.ITextEditingFocus? editingFocus = null,
        IHandoutLayout? handoutLayout = null,
        PulseOffice.UI.Controls.Services.IDocumentKeyScope? keys = null,
        ISlideFactory? masterSlides = null,
        IPlainTextPositions? plainPositions = null,
        ITextEditSplice? splice = null,
        PulseOffice.Drawing.Shapes.IShapeRichText? shapeRichText = null,
        ISlideKeyNavigation? slideKeys = null,
        PulseOffice.Drawing.Shapes.IShapeTextEditing? shapeTextEditing = null,
        PulseOffice.UI.Controls.Services.IContextMenuKey? menuKey = null,
        PulseOffice.UI.Controls.Rulers.IParagraphRuler? paragraphRuler = null,
        PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys? nudges = null,
        PulseOffice.Drawing.Assets.IImageExtents? extents = null,
        IDeckLinkTips? linkTips = null,
        IDeckPaneSizes? paneSizes = null,
        PulseOffice.UI.Controls.Tables.ITableEdgeChrome? tableEdges = null,
        IOutlineLevelFormats? outlineLevels = null,
        PulseOffice.UI.Commands.IGuardedEdits? guardedEdits = null,
        IAnimationPainting? painting = null,
        IMotionPaths? motionPaths = null)
    {
        Avalonia.Automation.AutomationProperties.SetControlTypeOverride(this, Avalonia.Automation.Peers.AutomationControlType.Pane);
        _masters = masters;
        _connectors = connectors;
        _chords.Attach(this);
        var keyNavigation = slideKeys ?? new SlideKeyNavigation();
        var focus = editingFocus ?? new PulseOffice.UI.Controls.Text.TextEditingFocus();
        var word = caretWord ?? new CaretWord();
        _deck = deck;
        _actions = actions;
        _texts = texts;
        _drawing = drawing;
        _design = design;
        _forms = forms;
        _deckContext = deckContext;
        _slideRenderer = renderer;
        _canvas = new SlideView(renderer) { Size = deck.Size, Editable = true, Grid = deck.Grid, Deck = deck, Focusable = true, FocusAdorner = null };
        _canvas.Accessible = new SlideAccessibleSelection(_canvas, texts);
        _state = new DeckViewState(deck, actions, texts, _canvas, _options);
        _announcer = new DeckAnnouncer(_state, actions, deckContext);
        _comments = new DeckCommentInPlace(_state, _canvas);
        var text = new DeckTextServices(composer, caretGeometry, plainPositions, editing, splice, word, focus);
        _notes = new DeckNotesSync(_state, actions, _options, new DeckNotesPane(texts, text.Field, 90, 220) { IsVisible = false }, formatter ?? new RichTextFormatter());
        _notes.Pane.Engaged += (_, _) => _announcer.Announce();
        if (linkTips is not null)
        {
            _canvas.PointerMoved += (_, e) => linkTips.Show(_canvas, linkTips.At(_canvas, e.GetPosition(_canvas)));
            _canvas.PointerExited += (_, _) => linkTips.Show(_canvas, null);
        }

        _correction = new DeckTextCorrection(_state, autoCorrect, autoCorrectSettings, spelling);
        _player = new DeckAnimationPlayer(_state, scheduler);
        _colorBar = new DeckColorBar(_state);
        _proofing = new DeckProofing(_state, spelling, autoSpell, userWords);
        var stillImages = new PulseOffice.UI.Controls.Objects.StillImageProbe();
        var stripLayout = new SlideStripLayout();
        _paneSizes = paneSizes ?? new SessionDeckPaneSizes();
        _filmstrip = new DeckFilmstrip(_state, this, renderer, keyNavigation, contextMenus, stillImages, new DeckSectionHeaders(actions, texts, stripLayout, _deck), stripLayout, _paneSizes);
        var richShapes = shapeRichText ?? new PulseOffice.Drawing.Shapes.ShapeRichText();
        _shapes = new DeckShapeTextEditing(_state, this, _filmstrip,
            new PulseOffice.UI.Controls.Shapes.ShapeTextEditor(shapeTextEditing ?? new PulseOffice.Drawing.Shapes.ShapeTextEditing(), new PulseOffice.Drawing.Shapes.ShapeTextInk(), new PulseOffice.UI.Controls.Shapes.ShapeBrushes(), focus, word),
            richShapes, new PulseOffice.Presentations.UI.Rendering.SlideBackdrop());
        _rulers = new DeckRulers(new DeckRulerSources(_canvas, () => _state.Target, () => _deck.Grid.ShowRulers && ShowsStage, formatter ?? new RichTextFormatter(), paragraphRuler ?? new PulseOffice.UI.Controls.Rulers.ParagraphRuler()));
        _text = new DeckTextEditing(_state, this, _filmstrip, _shapes, _correction, _rulers, _ancestry,
            text.Composer, text.Caret, text.Positions, text.Editing, text.Splice, word, focus, outlineLevels ?? new OutlineLevelFormats());
        _navigation = new DeckStageNavigation(_state, this, zoomLadder ?? new PulseOffice.UI.Controls.Zoom.ZoomLadder());
        _menus = new DeckCanvasMenus(_state, this, _text, _shapes, _filmstrip, _ancestry, contextMenus, contextChooser,
            menuKey ?? new PulseOffice.UI.Controls.Services.ContextMenuKey(), drawing) { Spelling = spelling };
        _canvasEditing = new DeckCanvasEditing(_state, this, connectors, drawing, painting ?? new AnimationPainting(), motionPaths ?? new MotionPaths());
        var tableKeys = new DeckTableKeys(new PulseOffice.Document.Embedding.TableStructure(new PulseOffice.Document.Tables.TableSpans(), new PulseOffice.Document.Tables.ColumnWidths()));
        var cellEditor = new DeckTableCellEditor(_state, tableKeys, _shapes, new DeckTableCellShapes(), richShapes);
        _cellEditor = cellEditor;
        _tableEdges = new DeckTableEdges(_state,
            new PulseOffice.Document.Embedding.TableStructure(new PulseOffice.Document.Tables.TableSpans(), new PulseOffice.Document.Tables.ColumnWidths()),
            new PulseOffice.Document.Embedding.TableEdgeResizing(new PulseOffice.Document.Tables.ColumnWidths(), new PulseOffice.Document.Embedding.TableGeometry()),
            new PulseOffice.Document.Embedding.TableGeometry(),
            tableEdges ?? new PulseOffice.UI.Controls.Tables.TableEdgeChrome(texts), guardedEdits);
        var nudgeKeys = nudges ?? new PulseOffice.UI.Controls.Shapes.ObjectNudgeKeys();
        _stageKeys = new DeckStageKeys(_state, this, _text, _shapes, _canvasEditing, drawing, keyNavigation,
            keys ?? new PulseOffice.UI.Controls.Services.DocumentKeyScope(), _chords, nudgeKeys,
            tableKeys, cellEditor, new SlideObjectCycle(), new DeckPathKeys(_state, drawing, new PulseOffice.Drawing.Freeform.PathEditing(), new MotionPathGeometry(), nudgeKeys), new DeckChromeKeys(nudgeKeys));
        _chrome = new DeckChromeChoice(_state);
        _inspector = new DeckInspector(_state, this, _player, new PulseOffice.Presentations.UI.Motion.DeckElementNames(_state.Texts));
        _modes = new DeckModeViews(_state, this, renderer,
            new DeckMasterViews(_state, this, renderer, handoutLayout ?? new HandoutLayout(), masterSlides ?? new SlideFactory(), new DeckChoiceNames(_state.Texts),
                new Design.LayoutChoices(new DeckChoiceNames(_state.Texts))), _correction, stillImages, new DeckOutlineText(), new OutlineSlideMatching(), new OutlineBlockMove(new DeckOutlineText()), new OutlineBlockTransfer(new DeckOutlineText()),
            new DeckSectionHeaders(actions, texts, stripLayout, _deck), stripLayout, _paneSizes, text.Field, contextMenus, keyNavigation);
        _menus.SorterPanel = () => _modes.SorterPanel;
        _insertion = new DeckObjectInsertion(_state, this, new DeckImagePlacement(images, extents ?? new PulseOffice.Drawing.Assets.ImageExtents()), new PicturePlaceholders());

        AddHandler(KeyDownEvent, _menus.OnMenuKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _text.Attach();
        _text.LiveTextChanged += () => PendingEdited?.Invoke(this, EventArgs.Empty);
        _shapes.Attach();
        cellEditor.Attach();
        _tableEdges.Attach();
        _canvas.SelectionChanged += OnCanvasSelectionChanged;
        _canvas.MotionPathSelected += (_, _) => { _inspector.FollowEffect(_canvas.SelectedMotionPath?.Effect.Id); _announcer.Announce(); };
        _canvas.ChromeSelected += (_, _) => _announcer.Announce();
        _canvas.ChromeMoved += (_, moved) => _chrome.Current()?.Move(moved.Bounds);
        _comments.Attach();
        var live = new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts);
        foreach (var (control, key) in new (Control, string)[] { (_rulers.Horizontal, "ruler.horizontal"), (_rulers.Vertical, "ruler.vertical"), (_canvas, "a11y.slideEditor") })
            live.Name(control, catalog => catalog[key]);
        _canvas.SelectionChanged += (_, _) => _rulers.Update();
        _canvasEditing.Attach();
        _canvas.TableCellPicked += (_, picked) => _ = !picked.Extend && BeginTableCell();
        _canvas.Drawing = _drawing;

        Content = Build();

        _deck.Changed += OnDeckChanged;
        _notes.Follow(() => { if (_state.Mode != DeckViewMode.Normal) RefreshMode(); _announcer.AnnounceIfChanged(); });
        _actions.SlideFocusRequested += (_, slide) =>
        {
            _lastEditedId = slide.Id;
            Select(slide);
        };
        _actions.SlideReplaced += (_, replacement) =>
        {
            if (!ReferenceEquals(_state.Current, replacement.Before)) return;
            _lastEditedId = replacement.After.Id;
            _state.Current = replacement.After;
            Sync();
            AttachContext();
        };

        stripLayout.FoldingChanged += (_, _) =>
        {
            _filmstrip.BuildFilmstrip();
            if (_state.Mode == DeckViewMode.Sorter) RefreshMode();
        };

        _state.Current = _deck.Slides.Count > 0 ? _deck.Slides[0] : null;
        Sync();
    }

    public bool HasPendingEdits => _text.PendingText() is not null;

    public event EventHandler? PendingEdited;

    public Presentation CopyWithPendingEdits() => _text.CopyWithPendingText(_deck);

    public void CommitPendingEdits()
    {
        _text.CommitEditor();
        _notes.StoreShown();
        _modes.CommitPendingEdits(_state.Current);
    }

    public Motion.StageTransitionPreview? TransitionPreview => _transitionPreview;

    public void PreviewTransition(SlideTransition? transition)
    {
        if (_transitionPreview is not { } preview) return;
        if (transition is null || _state.Current is not { } slide)
        {
            preview.Stop();
            return;
        }
        if (preview.IsPlaying && preview.Playing == transition) return;
        preview.Play(_deck, slide, transition);
    }

    private Control Build()
    {
        var railPanel = _filmstrip.BuildRail();

        var stage = new Panel { Background = Brushes.Transparent, Children = { _canvas, _state.Overlay } };
        _transitionPreview = new Motion.StageTransitionPreview(stage, _canvas, new SlideImageRenderer(_slideRenderer), new TransitionStage(), _slideRenderer);
        stage.DoubleTapped += new DeckStageDoubleTap(_state, _actions, _canvas, _text, _shapes, () => ChartParts, () => ObjectEditing, () => FileInsertion).OnDoubleTapped;
        stage.AddHandler(PointerPressedEvent, OnStagePressed,
            Avalonia.Interactivity.RoutingStrategies.Tunnel);

        var stageScroll = new ScrollViewer
        {
            Content = stage,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
        _navigation.Scroll = stageScroll;
        stageScroll.AddHandler(PointerWheelChangedEvent, _navigation.OnStageWheel,
            Avalonia.Interactivity.RoutingStrategies.Tunnel);

        var stageColumn = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto") };
        _colorBar.BuildColorBar();
        Grid.SetRow(_colorBar.Panel, 3);
        stageColumn.Children.Add(_colorBar.Panel);
        var ruled = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,*") }.KeepsLeftToRight();
        Grid.SetColumn(_rulers.Horizontal, 1);
        Grid.SetRow(_rulers.Vertical, 1);
        Grid.SetRow(stageScroll, 1);
        Grid.SetColumn(stageScroll, 1);
        ruled.Children.Add(_rulers.Horizontal);
        ruled.Children.Add(_rulers.Vertical);
        ruled.Children.Add(stageScroll);
        Grid.SetRow(ruled, 1);
        Grid.SetRow(_notesPanel, 2);
        _notesPanel.Sized(DeckNotesPane.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
        _options.Changed += (_, _) => ApplyOptions();
        _options.ZoomToSelection = _navigation.ZoomToSelection;
        stage.PointerMoved += _navigation.OnStagePointerMoved;
        stage.PointerReleased += (_, _) => _navigation.EndPan();
        stageColumn.Children.Add(ruled);
        stageColumn.Children.Add(_notesPanel);

        var stageHost = new Border
        {
            Child = stageColumn,
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge)).Themed(Border.BackgroundProperty, Palette.Keys.Canvas);

        var inspectorPanel = _inspector.BuildPanel();

        var layout = new DeckColumns(railPanel, stageHost, inspectorPanel, _filmstrip.FitInto);
        _railPanel = railPanel;

        _normalLayout = layout;
        _columns = layout;
        _ = new PulseOffice.UI.Controls.Navigation.KeyboardFocusFrame(stageHost, _canvas);
        _regions =
        [
            new PulseOffice.UI.Controls.Navigation.DelegateWindowRegion(
                () => railPanel.IsEffectivelyVisible && (_filmstrip.CurrentThumbnailFrame is not null || _filmstrip.Pane is not null),
                () => railPanel.IsKeyboardFocusWithin,
                () =>
                {
                    if (_filmstrip.Pane is not null) return _filmstrip.FocusPane();
                    if (_filmstrip.CurrentThumbnailFrame is not { } current) return false;
                    current.BringIntoView();
                    return current.Focus(NavigationMethod.Tab);
                }),
            new PulseOffice.UI.Controls.Navigation.DelegateWindowRegion(() => stageHost.IsEffectivelyVisible, () => stageHost.IsKeyboardFocusWithin, () =>
            {
                if (_shapes.Editor.IsEditing || _text.Editor is not null) FocusDocument();
                else _canvas.Focus(NavigationMethod.Tab);
                return true;
            }),
            new PulseOffice.UI.Controls.Navigation.ControlWindowRegion(inspectorPanel),
        ];
        _modeHost.Children.Add(layout);
        _options.SetInspector(_paneSizes.InspectorOpen);
        return _modeHost;
    }

    public void SetViewMode(DeckViewMode mode)
    {
        if (_state.Mode == mode) return;
        _state.Mode = mode;

        RefreshMode();

        AttachContext();
        PublishSelection();
    }

    public DeckViewMode ViewMode => _state.Mode;

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _state.Target = BuildTarget();
        _deckContext.Attach(this, _state.Target);
        _drawing.Changed += OnDrawingStateChanged;
        _deck.Grid.GuidesChanged += OnDrawingStateChanged;
        _texts.LanguageChanged += OnLanguageChanged;
        if (_shownLanguage is { } shown && shown != _texts.Language) OnLanguageChanged(this, EventArgs.Empty);
        _shownLanguage = _texts.Language;
        _proofing.StartProofing(DictionaryChanges);
        if (FindHighlights is not null) FindHighlights.Changed += OnFindHighlightsChanged;
        OnFindHighlightsChanged(this, EventArgs.Empty);
        StartForms();
        _state.SelectedChanged += OnSelectedChanged;
        PublishSelection();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (TopLevel.GetTopLevel(this) is not null) PublishSelection();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void OnSelectedChanged(object? sender, EventArgs e)
    {
        PublishSelection();
        _inspector.FollowSelection(_state.Selected);
    }

    private void OnFindHighlightsChanged(object? sender, EventArgs e) =>
        _canvas.Found = FindHighlights is { } highlights && highlights.QueryOf(_deck) is { } query ? text => highlights.SpansIn(query, text) : null;

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _shownLanguage = _texts.Language;
        _filmstrip.RefreshCaption();
        _notesPanel.Retitle();
        _inspector.ResetMotion();
    }

    private void OnDrawingStateChanged(object? sender, EventArgs e) => _announcer.Announce();

    public PulseOffice.UI.Controls.Forms.IFormControlFieldEditor? FieldEditor { get; init; }

    public PulseOffice.Document.Forms.IFormFocusOrder? FocusOrder { get; init; }

    public PulseOffice.UI.Controls.Review.ICommentInPlace? CommentInPlace { get => _comments.InPlace; init => _comments.InPlace = value; }

    public PulseOffice.UI.Controls.Spelling.ISpellingMenu? SpellingMenu { init => _menus.SpellingMenu = value; }

    private void StartForms()
    {
        _canvas.Forms = _forms;
        _canvas.FieldEditor = FieldEditor;
        if (_design is null) return;
        var starting = !_formsStarted;
        _formsStarted = true;
        _design.Changed += OnDesignChanged;
        OnDesignChanged(this, EventArgs.Empty);

        if (starting && !_design.IsDesigning && !_deck.FormSettings.OpenInDesignMode && _deck.FormSettings.AutomaticFocus && _state.Current is { } slide
            && FocusOrder?.First([.. slide.Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<PulseOffice.Document.Forms.FormControlObject>()]) is { } first)
            _state.Target?.Select([slide.Elements.OfType<ObjectElement>().First(element => ReferenceEquals(element.Content, first))]);
    }

    private void OnDesignChanged(object? sender, EventArgs e)
    {
        _canvas.DesignMode = _design?.IsDesigning ?? true;
        _canvas.InvalidateVisual();
        _announcer.Announce();
    }

    private DeckTarget BuildTarget() => new(
        _deck, _actions,
        () => _state.EditsMaster ? null : _state.Current,
        () => CurrentSlideIndex,
        () => _player.TogglePlay(),
        ApplyTextFormat,
        () => _chrome.Current() is not null || ActiveNotes() is not null || _state.Editing is not null || _state.SelectedText is not null || _shapes.Editor.IsEditing || _state.Selected is ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject { Text.Length: > 0 } },
        () => _state.EditsMaster ? null : _state.Selected,
        () => _state.EditsMaster ? [] : _canvas.Selection,
        SelectElements,
        GoToSlide,
        () => _text.Editor?.SelectedText is { Length: > 0 } s ? s : null,
        SetViewMode,
        () => _state.Mode,
        LastEditedIndex,
        () => _canvas.Zoom,
        _navigation.SetZoom,
        () => _canvas.EffectiveZoom,
        () => IsTyping,
        _text.TypeAtCaret,
        _options,
        zoom => _navigation.SetZoom(zoom, record: false),
        (data, name) => _insertion.InsertImageBytes(data, name),
        (data, name, link) => _insertion.InsertImageBytes(data, name, link),
        _text.CommitSelection,
        () => _text.LiveEditing() ?? (_state.SelectedText is { } chosen ? _state.Current?.Find(chosen.Id) as TextElement : null),
        _text.EditorRange)
    {
        TextCaret = () => _text.Editor?.CaretIndex,
        TextProbe = _text.PendingProbe,
        LookupWord = _text.WordForLookup,
        SelectLookupWord = _text.SelectWordForLookup,
        CommentAnchor = _comments.AnchorAt,
        CommentPoint = () => _pressed is { } pressed && _state.Current is { } current && pressed.SlideId == current.Id ? pressed.Point : null,
        Chrome = _chrome.Current,
        MotionPath = () => _state.EditsMaster ? null : _canvasEditing.ChosenMotionPath(),
        ShowMotion = panel =>
        {
            _options.SetInspector(true);
            _inspector.Reveal(panel);
        },
        PreviewAnimation = effect =>
        {
            if (effect is null) _player.EndPreview();
            else _player.Preview(effect);
        },
        PreviewTransition = PreviewTransition,
        PlaceOf = id => _canvas.IsEffectivelyVisible && _canvas.Slide?.Find(id) is { } element
            ? new PulseOffice.UI.Controls.Formatting.ObjectPlace(_canvas, _canvas.BoundsOf(element))
            : null,
        SelectedSlides = () => _state.Slides.Ordered(_deck, _state.Current),
        SlidePaneFocused = () => _filmstrip.HasFocus,
        OnionSkinSlide = () => _onion.Under(_deck, _state.Current),
        SelectNotes = _notes.SelectRange,
        NudgeObjects = nudge => _stageKeys.Nudge(nudge),
        TakeDropAim = () =>
        {
            var aim = _dropAim;
            _dropAim = null;
            return aim;
        },
        MasterLayoutId = () => _state.MasterLayoutId,
        MasterSurface = () => _state.Mode == DeckViewMode.Master ? _state.MasterSurface : null,
        EditedMasterId = () => _state.EditedMasterId,
        SelectMasterLayout = id =>
        {
            _state.MasterLayoutId = id;
            if (_state.Mode == DeckViewMode.Master) RefreshMode();
        },
        ShapeText = () => _chrome.Current() is { } chrome ? chrome.Text : ActiveNotes() is { } field ? field.PendingProbe()?.Text ?? field.Text : _shapes.ShapeRichTextInFocus(),
        ShapeRange = () => _chrome.Current() is not null ? null : ActiveNotes() is { } notes ? notes.PendingProbe() is { } pended ? (pended.Start, pended.End) : notes.Selection : _shapes.Editor.PendingProbe() is { } probe ? (probe.Start, probe.End) : _shapes.Editor.IsEditing ? _shapes.Editor.Selection : null,
        InsertParagraphsAtCaret = _text.InsertParagraphsAtCaret,
        EditTableCell = BeginTableCell,
        EditText = id =>
        {
            if (_state.Current?.Find(id) is TextElement element) _text.BeginEdit(element);
        },
    };

    private PulseOffice.UI.Controls.Text.Editing.RichTextField? ActiveNotes() => _notes.IsActive ? _notes.Pane.Field : _modes.ActiveNotes();

    private void ApplyTextFormat(Func<RichText, (int Start, int End)?, RichText> transform)
    {
        if (ActiveNotes() is null && _chrome.Current() is { } chrome)
        {
            if (!_actions.IsReadOnly) chrome.Format(transform);
            return;
        }
        if (!_notes.Format(transform) && !_modes.FormatNotes(transform)) _text.ApplyTextFormat(transform);
    }

    private (string SlideId, PulseOffice.Foundation.Units.DocumentPoint Point)? _pressed;

    private int? LastEditedIndex() =>
        _lastEditedId is { } id && _deck.Slides.FirstOrDefault(slide => slide.Id == id) is { } slide
            ? _deck.IndexOf(slide)
            : null;

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _player.StopPlay();
        _state.SelectedChanged -= OnSelectedChanged;
        if (_state.Target is not null) _deckContext.Detach(_state.Target);
        _drawing.Leave();
        _drawing.Changed -= OnDrawingStateChanged;
        _deck.Grid.GuidesChanged -= OnDrawingStateChanged;
        _texts.LanguageChanged -= OnLanguageChanged;
        _proofing.StopProofing(DictionaryChanges);
        if (FindHighlights is not null) FindHighlights.Changed -= OnFindHighlightsChanged;
        if (_design is not null) _design.Changed -= OnDesignChanged;
    }

    public DeckActions Actions => _actions;

    public bool IsTyping => _text.Editor is not null || _shapes.Editor.IsEditing;

    public int CurrentSlideIndex => _state.Current is null ? 0 : Math.Max(0, _deck.IndexOf(_state.Current));

    public void ApplyReadOnly() => _inspector.ApplyReadOnly();

    private void Sync()
    {
        _state.Current = _currentKeeper.Keep(_deck, _state.Current);

        if (_state.Current is not null) _connectors.Reroute(_state.Current);

        _state.Syncing = true;

        _canvas.Size = _deck.Size;
        _canvas.DeckTheme = _deck.Theme;
        _canvas.Master = _deck.Master;

        _state.Syncing = false;

        _filmstrip.BuildFilmstrip();
        _inspector.BuildInspector();
        ApplyReadOnly();
        var survivors = _canvas.Selection
            .Select(s => _state.Current?.Find(s.Id))
            .OfType<SlideElement>()
            .ToList();
        _state.Selected = _state.Selected is null ? null : _state.Current?.Find(_state.Selected.Id);
        _state.SelectedText = _state.Selected as TextElement;
        if (survivors.Count > 1)
            _canvas.SetSelection(survivors, _state.Selected ?? survivors[^1]);
        else
            _canvas.SelectedElement = _state.Selected;
        _canvas.Chrome = _state.ChromeFor(_state.Current);
        _canvas.Fields = new PulseOffice.Presentations.SlideFieldsFactory().For(_deck, _state.Current);
        _canvas.Show(_state.Current);
        if (_state.Editing is not null && _state.Current?.Find(_state.Editing.Id) is null) _text.CommitEditor();
        if (_shapes.Editor.EditingId is { } shapeId && _state.Current?.Find(shapeId) is null) _shapes.Editor.Commit();
        if (_player.PlaysOther(_state.Current)) _player.StopPlay();
        _notes.Refresh();

        if (_state.Mode != DeckViewMode.Normal) RefreshMode();
        _rulers.Update();
        _announcer.Announce();
    }

    private void RefreshMode()
    {
        var shown = _modes.Build(_state.Mode, _normalLayout!);
        if (_modeHost.Children is not [var current] || !ReferenceEquals(current, shown))
        {
            _modeHost.Children.Clear();
            _modeHost.Children.Add(shown);
        }
        _filmstrip.ShowPane(_state.Mode == DeckViewMode.Outline ? _modes.OutlinePane() : null);
        ApplyOptions();
    }

    private bool ShowsStage => _state.Mode is DeckViewMode.Normal or DeckViewMode.Outline;

    private void ApplyOptions()
    {
        if (_railPanel is not null) _railPanel.IsVisible = _options.SlidePane || _state.Mode == DeckViewMode.Outline;
        _notes.Show(_options.NotesPane);
        if (_columns is not null) _columns.InspectorOpen = _options.Inspector;
        _paneSizes.InspectorOpen = _options.Inspector;
        _colorBar.Panel.IsVisible = _options.ColorBar;
        _canvas.ShowsEveryMotionPath = _options.Inspector;
        _canvas.ShowComments = _options.ShowComments;
        _canvas.OnionSkin = _options.OnionSkin ? _onion.Under(_deck, _state.Current) : null;
        _canvas.OnionSkinOpacity = _options.OnionSkinOpacity;
        _canvas.TableSelection = _options.TableCells;
        _canvas.Quality = _options.Quality;
        _canvas.OpenSlideGroupId = _options.OpenGroup?.SlideGroupId;
        _canvas.InvalidateVisual();
        _announcer.Announce();
    }

    private void Select(Slide slide)
    {
        _text.CommitEditor();
        _notes.StoreShown();
        _state.Current = slide;
        _notes.Load(slide);
        Sync();
        AttachContext();
    }

    private void OnStagePressed(object? sender, PointerPressedEventArgs e)
    {
        var secondary = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
        _pressed = secondary && _state.Current is { } pressedSlide && _canvas.SlidePointAt(e.GetPosition(_canvas)) is { } pressedPoint ? (pressedSlide.Id, pressedPoint) : null;
        if (secondary && _menus.OpenCanvasMenu(e)) return;
        if (_navigation.HandleTool(e)) return;

        if (_shapes.Editor.IsEditing && !(e.Source is Control pressed && (ReferenceEquals(pressed, _shapes.Editor) || _ancestry.IsInside(pressed, _shapes.Editor))))
            _shapes.Editor.Commit();

        if (_text.Editor is not null)
        {
            if (e.Source is Control source && _text.InEditor(source))
                return;
            _text.CommitEditor();
        }

        if (_text.Editor is null) _canvas.Focus();
    }

    public IReadOnlyList<PulseOffice.UI.Controls.Navigation.IWindowRegion> Regions => ShowsStage ? _regions : [new PulseOffice.UI.Controls.Navigation.ControlWindowRegion(this)];

    public void AimDrop(Point point) =>
        _dropAim = ShowsStage && this.TranslatePoint(point, _canvas) is { } local ? _canvas.SlidePointAt(local) : null;

    public void EndDrop() => _dropAim = null;

    public void FocusDocument()
    {
        if (ActiveNotes() is { } notes) notes.FocusKeepingSelection();
        else if (_shapes.Editor.IsEditing) _shapes.Editor.Box.Focus();
        else if (_text.Editor is not null) _text.Editor.Focus();
        else _canvas.Focus();
    }

    public PulseOffice.UI.Controls.Tables.ITableEdgeChrome TableEdges => _tableEdges.Chrome;

    private bool BeginTableCell()
    {
        if (_state.Current is not { } slide || _state.Selected is null || _actions.IsReadOnly) return false;
        if (slide.Find(_state.Selected.Id) is not ObjectElement { Content: PulseOffice.Document.Embedding.DataTableObject table } element) return false;
        var first = table.Style.HeaderRow ? PulseOffice.Document.Embedding.TableCellFormat.HeaderRow : 0;
        var range = _options.TableCells is { } cells && cells.ElementId == element.Id ? cells.Range : new PulseOffice.Document.Tables.TableCellRange(first, 0, first, 0);
        return _cellEditor.Begin(slide, element, range, null);
    }

    private void OnCanvasSelectionChanged(object? sender, SlideElement? element)
    {
        _state.Selected = element;
        _state.SelectedText = element as TextElement;
        AttachContext();
        PublishSelection();
    }

    private void PublishSelection() => new DeckPublishedSelection(_state, ObjectKinds).Publish(Workspace, this);

    public PulseOffice.Shell.IDocumentWorkspace? Workspace { get; init; }

    public PulseOffice.UI.Controls.Objects.IObjectSelectionKinds ObjectKinds { get; init; } = new PulseOffice.UI.Controls.Objects.ObjectSelectionKinds();

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        _stageKeys.TextInput(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _stageKeys.KeyDown(e);
    }

    private void GoToSlide(int index)
    {
        if (_deck.Slides.Count == 0) return;
        Select(_deck.Slides[Math.Clamp(index, 0, _deck.Slides.Count - 1)]);
    }

    private void SelectElements(IReadOnlyList<SlideElement> elements)
    {
        if (_state.Current is null) return;
        var live = elements.Select(e => _state.Current.Find(e.Id)).OfType<SlideElement>().ToList();
        _state.Selected = live.Count > 0 ? live[^1] : null;
        _state.SelectedText = _state.Selected as TextElement;

        if (live.Count > 1) _canvas.SetSelection(live, _state.Selected);
        else _canvas.SelectedElement = _state.Selected;

        AttachContext();
        Focus();
    }

    private void AttachContext()
    {
        if (_state.Target is not null) _deckContext.Attach(this, _state.Target);
    }

    public void ClaimActiveContext()
    {
        AttachContext();
        PublishSelection();
    }

    private IBrush Accent() => this.FindResource("PulseAccent") as IBrush ?? Brushes.OrangeRed;

    Control IDeckViewHost.View => this;

    IBrush IDeckViewHost.Accent() => Accent();

    void IDeckViewHost.AttachContext() => AttachContext();

    void IDeckViewHost.NotifyRibbon() => RibbonState?.Notify();

    TextElement? IDeckViewHost.LiveEditing() => _text.LiveEditing();

    TextOffsetMap IDeckViewHost.CommitEditor() => _text.CommitEditor();

    void IDeckViewHost.Reannounce() => _announcer.Announce();

    void IDeckViewHost.RefreshMode() => RefreshMode();

    void IDeckViewHost.Select(Slide slide) => Select(slide);

    void IDeckViewHost.GoToSlide(int index) => GoToSlide(index);

    void IDeckViewHost.SelectElements(IReadOnlyList<SlideElement> elements) => SelectElements(elements);

    public bool IsSharedModelReleased { get; private set; }

    private void OnDeckChanged(object? sender, EventArgs e)
    {
        _lastEditedId = _state.Current?.Id;
        Sync();
    }

    public void ReleaseSharedModel()
    {
        _deck.Changed -= OnDeckChanged;
        _notes.Unfollow();
        IsSharedModelReleased = true;
    }
}
