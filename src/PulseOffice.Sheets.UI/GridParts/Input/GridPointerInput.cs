using PulseOffice.Drawing.Shapes;
using PulseOffice.Document.Forms;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.GridParts.Gestures;
using PulseOffice.Sheets.UI.GridParts.Painting;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Sheets.UI.GridParts.Input;

internal sealed class GridPointerInput(
    GridViewport viewport,
    SheetSelection selection,
    GridDisplayOptions options,
    IGridSurface surface,
    GridNotifications notifications,
    GridObjectSelection objects,
    GridObjectRenderers renderers,
    GridGestureFactory gestures,
    FreeformDrawing drawing,
    GridOverlayPainter overlay,
    CellDecorationPainter decorations,
    IObjectOrdering ordering,
    IObjectManipulator manipulator,
    IAdjustHandleChrome adjusting,
    IObjectFrameChrome frame,
    IPathEditing pathEditing,
    IFormControlInteraction formInteraction,
    IGroupChildLinks groupLinks,
    GridCellLinkTarget cellLinks,
    GridNotePainter notes,
    ICommentBoxDrag noteDrag,
    PulseOffice.UI.Controls.Links.ILinkTips linkTips,
    PulseOffice.UI.Controls.Forms.IFormControlFieldEditor fieldEditor,
    SlicerPointer slicers,
    Avalonia.Controls.Control? host)
{
    private const double NoteGrip = 5;

    private const ulong LinkHoldMilliseconds = 500;
    private const double LinkSlop = 4;

    private readonly Dictionary<StandardCursorType, Cursor> _cursors = [];

    private (string Link, Point Point, ulong Timestamp)? _pendingLink;

    public GridGesture? Gesture { get; private set; }

    private readonly PulseOffice.Sheets.Addressing.SheetReferenceText _references = new();

    private string? Displayed(string? link) => link is null ? null : _references.DisplayedLink(link);

    public void AbandonForReferencePick()
    {
        if (Gesture is { EndsWithReferencePick: true }) Gesture = null;
    }

    public void AbandonControlScroll()
    {
        if (Gesture is FormControlScrollGesture) Gesture = null;
    }

    public void Press(Point point, PointerPressedEventArgs e, bool rightButton)
    {
        _pendingLink = null;
        if (rightButton)
        {
            if (!options.PickingReference) ShowContextMenu(point);
            e.Handled = true;
            return;
        }

        if (options.PickingReference)
        {
            PressSelection(point, e);
            e.Handled = true;
            return;
        }

        if (viewport.OutlineButtonAt(point) is { } outline)
        {
            notifications.Outline(outline);
            e.Handled = true;
            return;
        }

        if (drawing.Begin(point, e)) return;

        if (BeginPathEdit(point, e)) return;

        if (!options.DesignMode && ObjectAt(point) is { Content: FormControlObject form } control
            && (formInteraction.Responds(form.ControlKind) || fieldEditor.Edits(form.ControlKind, form.Properties))
            && !e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            PressControl(control, point, e);
            return;
        }

        if (!options.DesignMode && ObjectAt(point) is { } sliced && slicers.Press(sliced, point, e.KeyModifiers) is { Handled: true, Gesture: var slicing })
        {
            if (slicing is not null) Begin(slicing, e.Pointer);
            e.Handled = true;
            return;
        }

        if (BeginNoteDrag(point, e)) return;

        if (BeginPageBreakDrag(point, e)) return;

        if (FollowLink(point, e)) return;

        if (BeginAdjust(point, e)) return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && ObjectAt(point) is { } toggled)
        {
            objects.Toggle(toggled);
            e.Handled = true;
            return;
        }

        if (BeginObjectDrag(point, e)) return;

        if (ObjectAt(point) is { } hitObject)
        {
            objects.Select(hitObject);
            BeginObjectDrag(point, e);
            e.Handled = true;
            return;
        }

        objects.Select(null);

        if (BeginResize(point, e)) return;

        if (!selection.HasSeveralAreas && overlay.FillHandleRect().Inflate(3).Contains(point))
        {
            Begin(gestures.Fill(selection.Range), e.Pointer);
            e.Handled = true;
            return;
        }

        if (TryFilterButton(point)) return;
        if (TryChoiceButton(point))
        {
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None && e.ClickCount == 1 && cellLinks.LinkAt(point) is { } link)
            _pendingLink = (link, point, e.Timestamp);

        PressSelection(point, e);
    }

    public void Move(Point point, KeyModifiers modifiers)
    {
        if (_pendingLink is { } pending && (Math.Abs(point.X - pending.Point.X) > LinkSlop || Math.Abs(point.Y - pending.Point.Y) > LinkSlop))
            _pendingLink = null;

        if (Gesture is { Stage: GestureStage.BeforeDrawing } exclusive)
        {
            exclusive.Move(point, modifiers);
            return;
        }

        if (drawing.Drawing)
        {
            drawing.Continue(point);
            return;
        }

        ShowTipUnder(point);

        if (Gesture is { Stage: GestureStage.BeforeCursor } leading)
        {
            leading.Move(point, modifiers);
            return;
        }

        UpdateCursor(point);
        Gesture?.Move(point, modifiers);
    }

    public void Release(ulong timestamp)
    {
        drawing.Release();

        var ending = Gesture;
        Gesture = null;
        ending?.Release();

        if (_pendingLink is not { } pending) return;
        _pendingLink = null;
        if (timestamp - pending.Timestamp < LinkHoldMilliseconds) notifications.FollowLink(pending.Link);
    }

    private void Begin(GridGesture gesture, IPointer pointer)
    {
        Gesture = gesture;
        surface.Capture(pointer);
    }

    private void PressSelection(Point point, PointerPressedEventArgs e)
    {
        var hit = viewport.HitTest(point);
        if (hit.Address is null && !HeaderHit(hit)) return;

        var extends = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var adds = options.TakesAreas && !extends
            && (selection.IsAdding || e.KeyModifiers.HasFlag(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary));

        if (adds && !selection.IsSingleCell && Selected(hit))
        {
            var from = selection.Areas;
            Begin(gestures.TakingAway(from, hit), e.Pointer);
            selection.TakeAway(from, DeselectionGesture.Span(viewport, hit, hit));
            return;
        }

        switch (hit.Part)
        {
            case SheetGridView.GridPart.RowHeader:
                if (extends) selection.ExtendToRow(hit.Row);
                else if (adds) selection.AddRow(hit.Row);
                else selection.SelectRow(hit.Row);
                Begin(gestures.HeaderSelection(rows: true), e.Pointer);
                return;

            case SheetGridView.GridPart.ColumnHeader:
                if (extends) selection.ExtendToColumn(hit.Column);
                else if (adds) selection.AddColumn(hit.Column);
                else selection.SelectColumn(hit.Column);
                Begin(gestures.HeaderSelection(rows: false), e.Pointer);
                return;

            case SheetGridView.GridPart.Cell when hit.Address is { } pressed:
                var address = viewport.AnchorOf(pressed);

                if (extends) selection.ExtendTo(address);
                else if (adds) selection.AddFrom(address);
                else selection.MoveTo(address);

                Begin(gestures.Selection(), e.Pointer);
                return;
        }
    }

    private bool Selected(SheetGridView.GridHit hit) => hit.Address is { } address
        ? selection.Contains(viewport.AnchorOf(address))
        : selection.Contains(DeselectionGesture.Span(viewport, hit, hit));

    private bool HeaderHit(SheetGridView.GridHit hit) => hit.Part switch
    {
        SheetGridView.GridPart.RowHeader => hit.Row >= 0,
        SheetGridView.GridPart.ColumnHeader => hit.Column >= 0,
        _ => false,
    };

    private bool BeginResize(Point point, PointerPressedEventArgs e)
    {
        if (viewport.ColumnBorderAt(point) is var column and >= 0)
        {
            Begin(gestures.ColumnResize(column, point.X), e.Pointer);
            return true;
        }

        if (viewport.RowBorderAt(point) is var row and >= 0)
        {
            Begin(gestures.RowResize(row, point.Y), e.Pointer);
            return true;
        }

        return false;
    }

    private void UpdateCursor(Point point)
    {
        surface.ShowCursor(CursorOf(
            options.PickingReference ? StandardCursorType.Cross
            : viewport.ColumnBorderAt(point) >= 0 ? StandardCursorType.SizeWestEast
            : viewport.RowBorderAt(point) >= 0 ? StandardCursorType.SizeNorthSouth
            : NoteCursor(point) is { } note ? note
            : PageBreakAt(point) is { } pageBreak ? pageBreak.IsRow ? StandardCursorType.SizeNorthSouth : StandardCursorType.SizeWestEast
            : PrintAreaEdgeAt(point) is { } edge ? edge.IsRow ? StandardCursorType.SizeNorthSouth : StandardCursorType.SizeWestEast
            : ObjectAt(point) is null && cellLinks.LinkAt(point) is not null ? StandardCursorType.Hand
            : StandardCursorType.Arrow));
    }

    private StandardCursorType? NoteCursor(Point point)
    {
        if (options.DesignMode || notes.NoteAt(point) is not { } note) return null;
        var upright = viewport.Upright(note.Bounds, point);
        return noteDrag.EdgesAt(note.Bounds.Width, note.Bounds.Height, upright.X - note.Bounds.X, upright.Y - note.Bounds.Y, NoteGrip) switch
        {
            NoteBoxEdges.Left | NoteBoxEdges.Top => StandardCursorType.TopLeftCorner,
            NoteBoxEdges.Right | NoteBoxEdges.Top => StandardCursorType.TopRightCorner,
            NoteBoxEdges.Left | NoteBoxEdges.Bottom => StandardCursorType.BottomLeftCorner,
            NoteBoxEdges.Right | NoteBoxEdges.Bottom => StandardCursorType.BottomRightCorner,
            NoteBoxEdges.Left => StandardCursorType.LeftSide,
            NoteBoxEdges.Right => StandardCursorType.RightSide,
            NoteBoxEdges.Top => StandardCursorType.TopSide,
            NoteBoxEdges.Bottom => StandardCursorType.BottomSide,
            _ => StandardCursorType.SizeAll,
        };
    }

    private Cursor CursorOf(StandardCursorType type)
    {
        if (type == StandardCursorType.Arrow) return Cursor.Default;
        if (_cursors.TryGetValue(type, out var cursor)) return cursor;

        cursor = new Cursor(type);
        _cursors[type] = cursor;
        return cursor;
    }

    private void ShowContextMenu(Point point)
    {
        if (ObjectAt(point) is { } target)
        {
            if (!objects.Contains(target)) objects.Select(target);
            notifications.ContextMenu(SheetGridView.ObjectMenu);
            return;
        }

        objects.Select(null);
        if (TryFilterButton(point)) return;

        var hit = viewport.HitTest(point);

        switch (hit.Part)
        {
            case SheetGridView.GridPart.RowHeader when hit.Row >= 0:
                if (!selection.Areas.Any(area => area.IsWholeRows && area.Contains(new CellAddress(hit.Row, 0))))
                    selection.SelectRow(hit.Row);

                notifications.ContextMenu("row");
                return;

            case SheetGridView.GridPart.ColumnHeader when hit.Column >= 0:
                if (!selection.Areas.Any(area => area.IsWholeColumns && area.Contains(new CellAddress(0, hit.Column))))
                    selection.SelectColumn(hit.Column);

                notifications.ContextMenu("column");
                return;

            case SheetGridView.GridPart.Cell when hit.Address is { } address:
                if (!selection.Contains(address)) selection.MoveTo(viewport.AnchorOf(address));

                notifications.ContextMenu(SheetGridView.CellMenu);
                return;
        }
    }

    private void ShowTipUnder(Point point)
    {
        if (ObjectAt(point) is { } placed)
        {
            var objectLink = LinkAt(placed, point);
            surface.ShowTip(linkTips.Text(Displayed(objectLink), objectLink == placed.Hyperlink ? placed.HyperlinkTip : null));
            return;
        }

        if (viewport.CellAt(point) is not { } address || viewport.Sheet is not { } sheet)
        {
            surface.ShowTip(null);
            return;
        }

        if (sheet.Comments.GetValueOrDefault(address) is { } comment)
        {
            surface.ShowTip(
                string.Join("\n", new[] { Line(comment.Author, comment.Text) }.Concat(comment.Replies.Select(reply => Line(reply.Author, reply.Text)))),
                viewport.ToScreen(viewport.MergedRect(address)));
            return;
        }

        surface.ShowTip(linkTips.Text(Displayed(sheet[address].Hyperlink), sheet[address].HyperlinkTip)
                        ?? options.ErrorTips.Text(viewport.Engine.GetValue(new SheetCell(viewport.SheetIndex, address))));
    }

    private string Line(string? author, string text) => author is { Length: > 0 } ? $"{author}: {text}" : text;

    private bool TryFilterButton(Point point)
    {
        if (viewport.Sheet is not { } sheet) return false;
        if (viewport.HitTest(point) is not { Part: SheetGridView.GridPart.Cell, Address: { } address }) return false;
        if (decorations.FilterButtonAt(sheet, address) is not { } offset) return false;

        var box = decorations.FilterButtonBox(viewport.CellRect(address));
        if (!box.Contains(point)) return false;

        notifications.Filter(new SheetGridView.FilterButtonRequest(offset, viewport.ToScreen(box)));
        return true;
    }

    private bool TryChoiceButton(Point point)
    {
        if (viewport.Sheet is null) return false;
        foreach (var address in options.StandingChoices())
        {
            if (!overlay.ChoiceButtonBounds(address).Contains(point)) continue;
            selection.MoveTo(address);
            notifications.Choices(address);
            return true;
        }
        if (!selection.IsSingleCell) return false;
        var active = viewport.AnchorOf(selection.Active);
        if (!options.ChoicesAvailable(active) || !overlay.ChoiceButtonBounds().Contains(point)) return false;

        notifications.Choices(active);
        return true;
    }

    private const double PageBreakGrip = 3;

    private (bool IsRow, int Index, bool Manual)? PageBreakAt(Point point)
    {
        if (!options.ShowPageBreaks || options.DesignMode || viewport.Sheet is not { } sheet || !viewport.GridArea().Contains(point)) return null;
        var automatic = options.AutomaticPageBreaks;
        foreach (var (row, manual) in sheet.RowBreaks.Select(row => (row, true)).Concat(automatic.Rows.Select(row => (row, false))))
            if (Math.Abs(viewport.CellRect(new CellAddress(row, 0)).Y - point.Y) <= PageBreakGrip) return (true, row, manual);
        foreach (var (column, manual) in sheet.ColumnBreaks.Select(column => (column, true)).Concat(automatic.Columns.Select(column => (column, false))))
            if (Math.Abs(viewport.CellRect(new CellAddress(0, column)).X - point.X) <= PageBreakGrip) return (false, column, manual);
        return null;
    }

    private bool BeginPageBreakDrag(Point point, PointerPressedEventArgs e)
    {
        if (PageBreakAt(point) is { } found)
            Begin(new PageBreakGesture(options, surface, notifications, viewport, found.IsRow, found.Index, found.Manual), e.Pointer);
        else if (PrintAreaEdgeAt(point) is { } edge)
            Begin(new PrintAreaEdgeGesture(options, surface, notifications, viewport, edge), e.Pointer);
        else return false;
        e.Handled = true;
        return true;
    }

    private SheetGridView.PrintAreaEdge? PrintAreaEdgeAt(Point point)
    {
        if (!options.ShowPageBreaks || options.DesignMode || viewport.Sheet is not { } sheet || !viewport.GridArea().Contains(point)) return null;
        var areas = sheet.PrintRanges.Count > 0 ? sheet.PrintRanges.ToList() : Bounds(options.AutomaticPageBreaks.Pages);
        for (var index = 0; index < areas.Count; index++)
        {
            var area = areas[index];
            var box = new Rect(viewport.CellRect(area.Start).TopLeft, viewport.CellRect(area.End).BottomRight);
            var across = point.X >= box.Left - PageBreakGrip && point.X <= box.Right + PageBreakGrip;
            var along = point.Y >= box.Top - PageBreakGrip && point.Y <= box.Bottom + PageBreakGrip;
            if (across && Math.Abs(point.Y - box.Bottom) <= PageBreakGrip) return new(index, area, SheetGridView.PrintAreaSide.Bottom);
            if (along && Math.Abs(point.X - box.Right) <= PageBreakGrip) return new(index, area, SheetGridView.PrintAreaSide.Right);
            if (across && Math.Abs(point.Y - box.Top) <= PageBreakGrip && area.Start.Row > 0) return new(index, area, SheetGridView.PrintAreaSide.Top);
            if (along && Math.Abs(point.X - box.Left) <= PageBreakGrip && area.Start.Column > 0) return new(index, area, SheetGridView.PrintAreaSide.Left);
        }
        return null;
    }

    private List<CellRange> Bounds(IReadOnlyList<CellRange> pages) =>
        pages.Count == 0 ? [] :
        [new CellRange(
            new CellAddress(pages.Min(page => page.Start.Row), pages.Min(page => page.Start.Column)),
            new CellAddress(pages.Max(page => page.End.Row), pages.Max(page => page.End.Column)))];

    private bool BeginNoteDrag(Point point, PointerPressedEventArgs e)
    {
        if (options.DesignMode || notes.NoteAt(point) is not { } note) return false;
        if (e.ClickCount == 2)
        {
            notifications.NoteEdit(note.Address);
            e.Handled = true;
            return true;
        }
        var edges = noteDrag.EdgesAt(note.Bounds.Width, note.Bounds.Height, point.X - note.Bounds.X, point.Y - note.Bounds.Y, NoteGrip);
        Begin(new NoteBoxGesture(options, surface, notifications, noteDrag, note.Address, note.Stored, note.Box, edges, point), e.Pointer);
        e.Handled = true;
        return true;
    }

    private bool FollowLink(Point point, PointerPressedEventArgs e)
    {
        var modifiers = e.KeyModifiers;
        if (!(modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta)) || modifiers.HasFlag(KeyModifiers.Shift)) return false;
        var link = ObjectAt(point) is { } placed ? LinkAt(placed, point) : cellLinks.LinkAt(point, whateverTheSetting: true);
        if (link is null) return false;
        notifications.FollowLink(link);
        e.Handled = true;
        return true;
    }

    private string? LinkAt(PlacedObject placed, Point point)
    {
        var bounds = viewport.BoundsOf(placed);
        point = viewport.Upright(bounds, point);
        if (placed.Content is ShapeGroupObject group && bounds.Width > 0 && bounds.Height > 0
            && groupLinks.MemberAt(group, (point.X - bounds.X) / bounds.Width, (point.Y - bounds.Y) / bounds.Height) is { } member
            && groupLinks.EffectiveLink(group, member) is { } own)
            return own;
        return placed.Hyperlink is { Length: > 0 } link ? link : null;
    }

    public bool Wheel(Point point, Vector delta) => ObjectAt(point) is { } placed && slicers.Scroll(placed, delta);

    private PlacedObject? ObjectAt(Point point)
    {
        if (viewport.Sheet is not { } sheet) return null;

        var drawn = ordering.Drawn(sheet);

        for (var index = drawn.Count - 1; index >= 0; index--)
            if (viewport.ShowsObjectAt(drawn[index], point)) return drawn[index];

        return null;
    }

    private bool BeginPathEdit(Point point, PointerPressedEventArgs e)
    {
        if (drawing.Tools is not { EditingPoints: true }) return false;
        if (objects.Last is not { Content: FreeformObject freeform } placed) return false;

        var bounds = viewport.BoundsOf(placed);
        if (bounds.Width <= 0 || bounds.Height <= 0) return false;
        point = viewport.Upright(bounds, point);

        var local = new PulseOffice.Drawing.Shapes.ShapePoint(
            (point.X - bounds.X) / bounds.Width, (point.Y - bounds.Y) / bounds.Height);

        var handle = pathEditing.HandleAt(freeform.Path, local, 8 / Math.Max(bounds.Width, bounds.Height));

        if (!handle.Exists) return false;

        Begin(gestures.PathEdit(placed, handle), e.Pointer);
        e.Handled = true;

        return true;
    }

    private void PressControl(PlacedObject placed, Point point, PointerPressedEventArgs e)
    {
        e.Handled = true;

        if (placed.Content is not FormControlObject form) return;

        var bounds = viewport.BoundsOf(placed);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        point = viewport.Upright(bounds, point);

        var relativeX = (point.X - bounds.X) / bounds.Width;
        var relativeY = (point.Y - bounds.Y) / bounds.Height;
        var horizontal = bounds.Width >= bounds.Height;

        var items = renderers.ItemsOf(viewport, form);
        var changed = formInteraction.Press(
            form.ControlKind, form.Properties, relativeX, relativeY, items.Count, horizontal, bounds.Height);
        if (host is not null && fieldEditor.Edits(form.ControlKind, form.Properties))
            fieldEditor.Edit(host, viewport.ToScreen(bounds), form.ControlKind, form.Properties with { Items = items }, edited =>
                notifications.FormControl(new FormControlInteractionEventArgs(placed, edited with { Items = form.Properties.Items })));

        if (form.ControlKind == FormControlKind.ScrollBar) Begin(gestures.FormControlScroll(placed), e.Pointer);

        if (changed is null) return;

        notifications.FormControl(new FormControlInteractionEventArgs(placed, changed));
    }

    private double AdjustSize => manipulator.HandleSize / 2 + 1;

    private bool BeginAdjust(Point point, PointerPressedEventArgs e)
    {
        if (objects.Last is not { } placed || objects.Adjustable(placed) is not { } shape) return false;
        var bounds = viewport.BoundsOf(placed);
        var frame = new AdjustFrame(bounds, viewport.RotationOf(placed));
        if (adjusting.Grip(shape, frame, viewport.Upright(bounds, point), AdjustSize + 1) is not { } grip) return false;

        Begin(gestures.ShapeAdjust(placed, grip), e.Pointer);
        e.Handled = true;
        return true;
    }

    private bool BeginObjectDrag(Point point, PointerPressedEventArgs e)
    {
        if (objects.Last is not { } placed) return false;

        var bounds = viewport.BoundsOf(placed);
        var box = new ObjectBox(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var rotation = viewport.LocalRotation(viewport.RotationOf(placed));
        var handle = frame.HandleAt(new FrameScene(box, rotation, Brushes.Transparent), point);

        if (handle is ObjectHandle.None) return false;

        Begin(gestures.ObjectDrag(handle, point, box, rotation, placed.Content), e.Pointer);
        e.Handled = true;
        return true;
    }
}
