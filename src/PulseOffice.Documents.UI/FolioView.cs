using PulseOffice.Foundation.Zoom;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Controls.Text.Editing;
using PulseOffice.UI.Theming;
using PulseOffice.UI.Controls.Theming;
using Avalonia.VisualTree;

namespace PulseOffice.Documents.UI;

public sealed record FolioViewServices(
    FolioCanvasServices Canvas,
    IActiveFolioContext Context,
    IDocumentWorkspace Workspace,
    IRibbonStateNotifier RibbonState,
    IFolioKeyMap Keys,
    IFolioContextMenus Menus,
    IFolioImages Images,
    FolioRulerServices Rulers,
    PulseOffice.Documents.Editing.IStyleEditing Styles,
    IFolioDrawingPlacement Drawing,
    IFolioDrawingTools Tools,
    PulseOffice.Documents.Editing.IDirectCursor DirectCursor,
    IFolioCaretSpeech Speech,
    IFolioObjectCycle Cycle,
    IFolioEditRefusals Refusals,
    PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys Nudges,
    IFolioEditingKeys EditingKeys,
    IFolioRegionEntry Regions,
    PulseOffice.Shell.ICommandRecorder? Recorder = null,
    IFolioObjectActivation? Activation = null,
    PulseOffice.UI.Commands.IGuardedEdits? Edits = null);

public sealed class FolioView : Grid, IDocumentViewRelease, IPendingEditsOwner, IDocumentFocusTarget, ITextEditingTarget, IInlineImeSurface, IActiveContextClaim, PulseOffice.UI.Controls.Services.IDropPointTarget
{
    private readonly FolioEditor _editor;
    private static readonly PulseOffice.UI.Controls.Shapes.NudgeSteps PointSteps = new(5, 1);

    private readonly FolioViewServices _services;
    private readonly FolioCanvas _canvas;
    private readonly PulseOffice.Documents.UI.Canvas.FolioTableEdges _tableEdges;
    private readonly TextInputSink _sink = new();
    private readonly IFolioSpokenPlace _spokenPlace;
    private readonly InlineImeClient _ime;
    private readonly PulseOffice.UI.Controls.Shortcuts.TypingChordGuard _chords = new();
    private readonly FolioTarget _target;
    private readonly FolioRulers _rulers;
    private readonly ScrollViewer _scroll;
    private readonly PulseOffice.UI.Controls.Forms.InputHelpNote _help = new("FormFieldHelp");
    private readonly Avalonia.Controls.Canvas _helpLayer = new() { IsHitTestVisible = false, ClipToBounds = true };

    public PulseOffice.Documents.UI.Canvas.FolioTableEdges TableEdges => _tableEdges;

    public FolioView(FolioEditor editor, FolioViewServices services)
    {
        this.KeepsLeftToRight();
        _editor = editor;
        _services = services;
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        _canvas = new FolioCanvas(editor, services.Canvas, scroll)
            .Themed(FolioCanvas.DeskProperty, Palette.Keys.Canvas);
        _canvas.Bind(FolioCanvas.AccentProperty, _canvas.GetResourceObservable("PulseAccent"));
        scroll.Content = _canvas;
        _tableEdges = new PulseOffice.Documents.UI.Canvas.FolioTableEdges(editor, _canvas, new PulseOffice.UI.Controls.Tables.TableEdgeChrome(services.Canvas.Texts), services.Edits);
        _tableEdges.Attach();
        Avalonia.Automation.AutomationProperties.SetName(_sink, services.Canvas.Texts["folio.surface.name"]);
        _sink.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        _sink.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        _rulers = new FolioRulers(editor, _canvas, scroll, services.Rulers);
        var live = new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(services.Canvas.Texts);
        live.Name(_rulers.Horizontal, catalog => catalog["ruler.horizontal"]);
        live.Name(_rulers.Vertical, catalog => catalog["ruler.vertical"]);
        _scroll = scroll;
        RowDefinitions = new RowDefinitions("Auto,*");
        ColumnDefinitions = new ColumnDefinitions("Auto,*");
        SetRow(_sink, 1);
        SetColumn(_sink, 1);
        SetRow(scroll, 1);
        SetColumn(scroll, 1);
        SetColumn(_rulers.Horizontal, 1);
        SetRow(_rulers.Vertical, 1);
        Children.Add(_sink);
        Children.Add(scroll);
        Children.Add(_rulers.Horizontal);
        Children.Add(_rulers.Vertical);
        SetRow(_helpLayer, 1);
        SetColumn(_helpLayer, 1);
        _helpLayer.Children.Add(_help.Box);
        Children.Add(_helpLayer);
        scroll.ScrollChanged += (_, _) => ShowFieldHelp();
        ApplyScrollBars();
        _ime = new InlineImeClient(this);

        _target = new FolioTarget(editor, () => _canvas.Zoom, SetZoom, () => _canvas.Scale / PageDesk.PointsToPixels, CopyAsync, CutAsync, PasteAsync)
        {
            NudgeObject = NudgeSelectedObject,
            PlaceOf = id => _canvas.IsEffectivelyVisible && _canvas.ObjectBounds(id) is { } bounds ? new PulseOffice.UI.Controls.Formatting.ObjectPlace(_canvas, bounds) : null,
            CommentAnchor = () => _canvas.IsEffectivelyVisible ? new PulseOffice.UI.Controls.Review.CommentPlace(_canvas, _canvas.CaretRectangle) : null,
            CaretPlace = () => _canvas.IsEffectivelyVisible ? new PulseOffice.UI.Controls.Formatting.ObjectPlace(_canvas, _canvas.CaretRectangle) : null,
            FocusDocument = FocusDocument,
        };

        _canvas.PointerPlaced += (_, _) => FocusDocument();
        _canvas.MenuRequested += (_, _) => services.Menus.Open(editor, _canvas, FocusDocument, _canvas.MenuOverText);
        _canvas.RegionRequested += (_, offer) => AddRegion(offer);
        _canvas.RegionEntered += (_, offer) => EditRegion(offer);
        _canvas.DirectCursorRequested += (_, target) => PlaceDirectCursor(target);
        _canvas.ObjectActivated += async (_, _) =>
        {
            if (services.Activation is not { } activation) return;
            if (_canvas.LastActivation is { } at) activation.PointChart(editor, at.Bounds, at.Point);
            await activation.ActivateAsync(editor, CancellationToken.None).ConfigureAwait(true);
        };
        _canvas.Drawn += (_, sketch) => services.Drawing.Place(editor, sketch, services.Tools.Connector);
        _sink.Accessible = new FolioAccessibleText(editor);
        _spokenPlace = new FolioSpokenPlace(services.Speech);
        _sink.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _sink.AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Tunnel);
        _chords.Attach(_sink);
        _sink.AddHandler(TextInputMethodClientRequestedEvent, OnClientRequested, RoutingStrategies.Bubble, handledEventsToo: true);
        _sink.GotFocus += (_, _) =>
        {
            Keyboard(true);
            Speak();
        };
        _sink.LostFocus += (_, _) =>
        {
            SetPreedit(null, null);
            Keyboard(false);
            Avalonia.Automation.Peers.ControlAutomationPeer.FromElement(_sink)?.RaisePropertyChangedEvent(
                Avalonia.Automation.AutomationElementIdentifiers.NameProperty, null, Avalonia.Automation.AutomationProperties.GetName(_sink));
        };
        editor.Changed += OnEditorChanged;
        editor.Refused += (_, verdict) => _services.Refusals.Report(verdict);
        editor.PreeditChanged += (_, _) =>
        {
            _canvas.Refresh();
            _canvas.EnsureCaretVisible();
        };
    }

    public FolioEditor Editor => _editor;

    public bool IsSharedModelReleased { get; private set; }

    public void ReleaseSharedModel()
    {
        _editor.Progressive?.Cancel();
        _editor.Dispose();
        IsSharedModelReleased = true;
    }

    public FolioRulers Rulers => _rulers;

    public void AddRegion(RegionOffer offer)
    {
        if (offer.Page >= _editor.Layout.Pages.Count || _editor.Gate.RefusesDocumentEdit()) return;
        if (offer.Existing)
        {
            var before = (_editor.Anchor, _editor.Caret);
            EditRegion(offer);
            var edit = new PulseOffice.UI.Controls.Services.ContextMenuChoice(_services.Canvas.Texts[offer.Header ? "folio.region.editHeader" : "folio.region.editFooter"], () => EditRegion(offer));
            var remove = new PulseOffice.UI.Controls.Services.ContextMenuChoice(_services.Canvas.Texts[offer.Header ? "folio.region.removeHeader" : "folio.region.removeFooter"], () =>
            {
                _editor.Select(before.Anchor, before.Caret);
                SetRegion(offer, false);
            });
            _services.Menus.OpenRegion(offer.Header, _canvas, offer.Button, [edit, remove]);
            return;
        }
        SetRegion(offer, true);
        EditRegion(offer);
    }

    private void SetRegion(RegionOffer offer, bool enabled)
    {
        if (offer.Page >= _editor.Layout.Pages.Count || _editor.Gate.RefusesDocumentEdit()) return;
        var name = _editor.Layout.Pages[offer.Page].StyleName;
        _editor.Change(() => _services.Styles.Change(_editor.Document, _editor.History, _editor.Document.Styles.Page, name,
            style => (offer.Header ? style.Header : style.Footer).Enabled = enabled, offer.Header ? "folio.page.header" : "folio.page.footer"));
    }

    private void EditRegion(RegionOffer offer)
    {
        if (_services.Regions.Enter(_editor, offer.Page, offer.Header)) FocusDocument();
    }

    private void ApplyScrollBars()
    {
        var layout = _services.Rulers.Layout;
        _scroll.HorizontalScrollBarVisibility = layout.HorizontalScrollBar ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
        _scroll.VerticalScrollBarVisibility = layout.VerticalScrollBar ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
        _rulers.Update();
    }

    public FolioCanvas Canvas => _canvas;

    public TextBox InputSink => _sink;

    public Visual TextViewVisual => _canvas;

    public Rect CaretRectangle => _canvas.CaretRectangle;

    public void SetPreedit(string? text, int? cursor) => _editor.SetPreedit(text, cursor);

    public void CommitPendingEdits() => SetPreedit(null, null);

    public void FocusDocument() => _sink.Focus();

    public void AimDrop(Point point)
    {
        if (this.TranslatePoint(point, _canvas) is not { } local || _canvas.PositionAt(local) is not { } position) return;
        _canvas.ShowRegionAt(local);
        _editor.PlaceCaret(position, false);
    }

    public void SetZoom(ViewZoom zoom)
    {
        _canvas.SetZoom(zoom);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => RevealAfterZoom(zoom.Mode == ViewZoomMode.FitWhole), Avalonia.Threading.DispatcherPriority.Loaded);
        Announce();
    }

    private bool _revealPending;

    private void RevealCaret() => RevealCaret(afterLayout: false);

    private void RevealCaret(bool afterLayout)
    {
        if (!afterLayout && !_revealPending && (!_canvas.IsMeasureValid || _canvas.CaretRectangle.Bottom > _scroll.Extent.Height))
        {
            _revealPending = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                _revealPending = false;
                UpdateLayout();
                RevealCaret(afterLayout: true);
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        }
        var before = _scroll.Offset.Y;
        _canvas.EnsureCaretVisible();
        var viewport = _scroll.Viewport.Height;
        if (viewport <= 0 || Math.Abs(_scroll.Offset.Y - before) <= viewport / 2) return;
        _scroll.Offset = new Vector(_scroll.Offset.X, Math.Max(0, _canvas.CaretRectangle.Top - viewport / 3));
    }

    private void RevealAfterZoom(bool wholePage)
    {
        UpdateLayout();
        if (wholePage && _canvas.CaretPage() is { } page)
        {
            var margin = Math.Max(0, (_scroll.Viewport.Height - page.Slot.Height) / 2);
            _scroll.Offset = new Vector(_scroll.Offset.X, Math.Max(0, page.Slot.Y - margin));
            return;
        }
        _canvas.EnsureCaretVisible();
    }

    public void Perform(TextEditingAction action)
    {
        switch (action)
        {
            case TextEditingAction.SelectAll:
                _editor.SelectAll();
                break;
            case TextEditingAction.Copy:
                _ = CopyAsync();
                break;
            case TextEditingAction.Cut:
                _ = CutAsync();
                break;
            case TextEditingAction.Paste:
                _ = PasteAsync();
                break;
            case TextEditingAction.Undo:
                _services.EditingKeys.Undo(_editor);
                break;
            case TextEditingAction.Redo:
                _services.EditingKeys.Redo(_editor);
                break;
        }
    }

    public Task CopyAsync() => _services.EditingKeys.CopyAsync();

    public Task CutAsync() => _services.EditingKeys.CutAsync();

    public Task PasteAsync() => _services.EditingKeys.PasteAsync();

    private void PlaceDirectCursor(PulseOffice.Documents.Editing.DirectCursorTarget target)
    {
        if (_editor.RefusesEdit(target.AfterParagraphId)) return;
        var position = _services.DirectCursor.Place(_editor.Document, _editor.History, target);
        _editor.Reflow();
        _editor.PlaceCaret(position, extend: false);
        FocusDocument();
    }

    public void ClaimActiveContext()
    {
        if (TopLevel.GetTopLevel(this) is not null) _services.Context.Attach(this, _target);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _services.Context.Attach(this, _target);
        _services.Rulers.Layout.Changed += OnLayoutChanged;
        _editor.MoveDisplay.Link();
        ApplyScrollBars();
        Announce();
        Avalonia.Threading.Dispatcher.UIThread.Post(FocusOnArrival, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void FocusOnArrival()
    {
        if (Attached()) FocusDocument();
        if (_formsStarted) return;
        _formsStarted = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (Attached()) _canvas.FocusFirstControl();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private bool _formsStarted;

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _services.Context.Detach(_target);
        _services.Rulers.Layout.Changed -= OnLayoutChanged;
        _editor.MoveDisplay.Unlink();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutChanged(object? sender, EventArgs e) => ApplyScrollBars();

    private void Keyboard(bool focused)
    {
        _canvas.HasKeyboard = focused;
        _canvas.Wake();
    }

    private void OnClientRequested(object? sender, TextInputMethodClientRequestedEventArgs e)
    {
        if (e.Client is { } client && !ReferenceEquals(client, _ime)) _ime.Wrap(client);
        if (e.Client is not null) e.Client = _ime;
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        e.Handled = true;
        if (_chords.Rejects(e) || e.Text is null) return;
        if (_services.Canvas.FormEvents.HoldsKeyboard(_editor))
        {
            if (e.Text == " ") _canvas.ActivateSelectedControl();
            return;
        }
        if (_editor.SelectedObjectId is { } selected && !_editor.Objects.EnterFrame(selected, null))
        {
            _editor.Objects.ReplaceWithText(e.Text);
            return;
        }
        var place = _services.Recorder is { IsRecording: true } recording ? recording.Locate() : null;
        if (!_editor.Type(e.Text)) return;
        if (_services.Recorder is { IsRecording: true } recorder)
            recorder.NoteCall(_editor.Document, new PulseOffice.Shell.ScriptCallStep("doc", "InsertText", [e.Text], AppendsText: true), place);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_services.Menus.IsMenuKey(e))
        {
            e.Handled = true;
            _services.Menus.OpenAt(_editor, _canvas, _canvas.CaretRectangle, FocusDocument);
            return;
        }
        if (_services.Tools.Tool != PulseOffice.UI.Controls.Drawing.DrawingTool.None && e.Key is Key.Escape or Key.Enter)
        {
            if (e.Key == Key.Escape || !_canvas.CompleteDrawing()) _canvas.CancelDrawing();
            e.Handled = true;
            return;
        }
        if (_editor.Brush.Sample is not null && e.Key == Key.Escape)
        {
            _editor.Brush.Arm(null);
            e.Handled = true;
            return;
        }
        if (_editor.SelectedObjectId is not null && _services.Nudges.Read(PulseOffice.Foundation.Modules.ModuleKind.Documents, e.Key, e.KeyModifiers) is { } nudge)
        {
            NudgeSelectedObject(nudge);
            e.Handled = true;
            return;
        }
        if (_editor.SelectedObjectId is not null && e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            _services.Cycle.Step(_editor, e.KeyModifiers == KeyModifiers.Shift ? -1 : 1);
            e.Handled = true;
            return;
        }
        if (_editor.SelectedObjectId is not null && e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key is Key.Delete or Key.Back)
            {
                if (!_services.Canvas.FormEvents.HoldsKeyboard(_editor)) _editor.Objects.Delete();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                _editor.SelectObject(null);
                e.Handled = true;
                return;
            }
            if (e.Key is Key.Home or Key.End) _editor.Objects.LeaveToText();
        }
        if (_services.Keys.Resolve(e.Key, e.KeyModifiers) is not { } action) return;
        e.Handled = true;
        if (e.Key is not (Key.Enter or Key.Back or Key.Delete)) _editor.Services.Assist.WithdrawCompletion(_editor);
        action.Apply(this);
    }

    private void OnEditorChanged(object? sender, EventArgs e)
    {
        _canvas.Refresh();
        RevealCaret();
        _ime.CaretMoved();
        Announce();
        ShowFieldHelp();
    }

    public PulseOffice.UI.Controls.Forms.InputHelpNote FieldHelp => _help;

    private void ShowFieldHelp()
    {
        if (_editor.ControlAt(_editor.Caret) is { Control.Title: { Length: > 0 } title } && _canvas.TranslatePoint(default, _helpLayer) is { } origin)
            _help.Show(title, string.Empty, _canvas.CaretRectangle.Translate(new Vector(origin.X, origin.Y)));
        else
            _help.Hide();
    }

    private void Announce()
    {
        if (!Attached()) return;
        var selected = _editor.HasSelection;
        var table = _editor.InTable ? SelectionKind.Table : SelectionKind.None;
        var item = _editor.SelectedObjectId is { } id ? _editor.Document.Objects.Find(id) : null;
        _services.Workspace.UpdateContext(this, context => context with
        {
            Selection = item is not null ? Kind(item) : (selected ? SelectionKind.TextRange : SelectionKind.TextCaret) | table,
            SelectedObject = item is not null ? _editor.SelectedObjectId : null,
            State = selected ? context.State | DocumentState.HasSelection : context.State & ~DocumentState.HasSelection,
        });
        _services.RibbonState.Notify();
        Speak();
    }

    private void Speak()
    {
        var spoken = _services.Speech.Describe(_editor);
        Avalonia.Automation.AutomationProperties.SetHelpText(_sink, spoken.Help);
        _sink.SetValue(PulseOffice.UI.Controls.Accessibility.AutomationNameChanges.HeldProperty, !_spokenPlace.HasMoved(_editor));
        Avalonia.Automation.AutomationProperties.SetName(_sink, spoken.Name);
        _sink.ClearValue(PulseOffice.UI.Controls.Accessibility.AutomationNameChanges.HeldProperty);
    }

    private bool Attached() => TopLevel.GetTopLevel(this) is not null;

    private SelectionKind Kind(PulseOffice.Documents.Objects.AnchoredObject item) => item.Content switch
    {
        PulseOffice.Documents.Objects.TextBoxContent => SelectionKind.Frame,
        PulseOffice.Documents.Objects.EmbeddedContent embedded => ObjectKinds.KindOf(embedded.Value),
        _ => SelectionKind.Shape,
    };

    public PulseOffice.UI.Controls.Objects.IObjectSelectionKinds ObjectKinds { get; init; } = new PulseOffice.UI.Controls.Objects.ObjectSelectionKinds();

    private bool NudgeSelectedObject(PulseOffice.UI.Controls.Shapes.ObjectNudge nudge)
    {
        if (_editor.SelectedObjectId is not { } nudged) return false;
        var (dx, dy) = nudge.Distance(PointSteps);
        if (nudge.Resizes) _services.Canvas.Mover.Resize(_editor, nudged, dx, dy);
        else _services.Canvas.Mover.Nudge(_editor, nudged, dx, dy);
        return true;
    }
}
