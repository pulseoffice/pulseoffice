using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed record EditedPath(FreeformPath Path, Rect Frame, Action<FreeformPath> Commit);

public sealed partial class SlideView
{
    private readonly IMotionPathOverlay _motionPaths;
    private MotionPathInks? _motionInks;
    private string? _motionPathId;

    public event EventHandler<(AnimationEffect Effect, string Path)>? MotionPathMoved;

    public event EventHandler? MotionPathSelected;

    public bool ShowsEveryMotionPath
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            InvalidateVisual();
        }
    }

    public DrawnMotionPath? SelectedMotionPath =>
        _motionPathId is { } id && _selection.Count == 1 && _primary is { } holder ? PathsOf(holder.Id).FirstOrDefault(path => path.Effect.Id == id) : null;

    public IReadOnlyList<DrawnMotionPath> DrawnMotionPaths()
    {
        if (!Editable || Slide is not { } slide) return [];
        if (!ShowsEveryMotionPath) return _primary is { } chosen ? PathsOf(chosen.Id) : [];
        return [.. slide.Animations.Where(effect => effect.Category == AnimationCategory.MotionPath).Select(effect => effect.TargetId).Distinct(StringComparer.Ordinal)
            .Where(id => slide.Find(id) is { Hidden: false }).SelectMany(PathsOf)];
    }

    public void SelectMotionPath(string? effectId)
    {
        var effect = effectId is null ? null : Slide?.Animations.FirstOrDefault(candidate => candidate.Id == effectId && candidate.Category == AnimationCategory.MotionPath);
        if (effect is not null && Slide!.Find(effect.TargetId) is { } holder && (_selection.Count != 1 || _primary?.Id != holder.Id))
        {
            SelectedElement = holder;
            SelectionChanged?.Invoke(this, holder);
        }
        if (_motionPathId == effect?.Id) return;
        _motionPathId = effect?.Id;
        MotionPathSelected?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    public bool PickMotionPath(Point point)
    {
        var hit = MotionPathAt(point);
        SelectMotionPath(hit?.Effect.Id);
        return hit is not null;
    }

    public EditedPath? PathInEditing()
    {
        if (_drawing is not { EditingPoints: true }) return null;
        if (SelectedMotionPath is { } motion)
            return new EditedPath(motion.Shape, motion.Frame, shape => MotionPathMoved?.Invoke(this, (motion.Effect, _motionPaths.PathOf(motion with { Shape = shape }))));
        return SelectedElement is ObjectElement { Content: FreeformObject freeform } element
            ? new EditedPath(freeform.Path, BoundsOf(element), path => FreeformPathEdited?.Invoke(this, (element, path)))
            : null;
    }

    private DrawnMotionPath? MotionPathAt(Point point)
    {
        var paths = DrawnMotionPaths();
        if (SelectedMotionPath is { } chosen && _motionPaths.LineAt([chosen], point) is not null) return chosen;
        return _motionPaths.LineAt([.. paths.Where(path => Slide?.Find(path.Effect.TargetId) is { } holder && !BoundsOf(holder).Contains(point))], point);
    }

    private IReadOnlyList<DrawnMotionPath> PathsOf(string elementId) =>
        Editable && Slide?.Find(elementId) is { } shown ? _motionPaths.Paths(Slide, shown, BoundsOf(shown), _target) : [];

    private bool PressMotionPath(Point point, PointerPressedEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || MotionPathGestureAt(point) is not { } gesture)
        {
            SelectMotionPath(null);
            return false;
        }
        _gesture = gesture;
        e.Pointer.Capture(this);
        e.Handled = true;
        InvalidateVisual();
        return true;
    }

    private MotionPathGesture? MotionPathGestureAt(Point point)
    {
        if (SelectedMotionPath is { } chosen)
        {
            if (_motionPaths.GripAt([chosen], point) is { } end) return Dragging(end);
            if (_motionPaths.Box(chosen) is { } box
                && _frame.HandleAt(new PulseOffice.UI.Controls.Shapes.FrameScene(box, 0, _frameAccent), point) is var handle and not (ObjectHandle.None or ObjectHandle.Body))
                return Transforming(chosen, handle, box, point);
        }
        else if (_primary is { } holder && _selection.Count == 1 && _motionPaths.GripAt(PathsOf(holder.Id), point) is { End: MotionPathEnd.Finish } finish)
        {
            SelectMotionPath(finish.Path.Effect.Id);
            return Dragging(finish);
        }

        if (MotionPathAt(point) is not { } line) return null;
        SelectMotionPath(line.Effect.Id);
        return new MotionPathGesture(this, line, (at, _) => _motionPaths.Moved(line, at - point));
    }

    private MotionPathGesture Dragging(MotionPathGrip grip) => new(this, grip.Path, (at, _) => _motionPaths.Dragged(grip, at));

    private MotionPathGesture Transforming(DrawnMotionPath path, ObjectHandle handle, ObjectBox box, Point origin)
    {
        var session = _manipulator.Begin(handle, box, 0);
        return new MotionPathGesture(this, path, (at, modifiers) =>
        {
            session.Track(at.X - origin.X, at.Y - origin.Y, at.X, at.Y, modifiers.HasFlag(KeyModifiers.Shift));
            return session.Rotating ? _motionPaths.Turned(path, session.Rotation) : _motionPaths.Fitted(path, session.Preview);
        });
    }

    private void DrawMotionPaths(DrawingContext context)
    {
        if (!Editable) return;
        var dragged = (_gesture as MotionPathGesture)?.Drawn;
        IReadOnlyList<DrawnMotionPath> drawn = [.. DrawnMotionPaths().Select(path => dragged?.Effect.Id == path.Effect.Id ? dragged : path)];
        if (drawn.Count == 0) return;
        _motionInks ??= new MotionPathInks(_helpline, new Pen(_frameAccent, 1.5), _frameAccent, _guideLine.Brush!);
        var chosen = SelectedMotionPath;
        _motionPaths.Draw(context, drawn, chosen?.Effect.Id, _motionInks);
        if (chosen is null || _drawing is { EditingPoints: true } || _motionPaths.Box(dragged ?? chosen) is not { } box) return;
        _frame.Draw(context, new PulseOffice.UI.Controls.Shapes.FrameScene(box, 0, _frameAccent));
    }

    private sealed class MotionPathGesture : CanvasGesture
    {
        private readonly DrawnMotionPath _start;
        private readonly Func<Point, KeyModifiers, DrawnMotionPath> _change;

        public MotionPathGesture(SlideView view, DrawnMotionPath start, Func<Point, KeyModifiers, DrawnMotionPath> change) : base(view)
        {
            _start = start;
            _change = change;
            Drawn = start;
        }

        public DrawnMotionPath Drawn { get; private set; }

        public override void Move(Point point, KeyModifiers modifiers)
        {
            Drawn = _change(point, modifiers);
            View.InvalidateVisual();
        }

        public override void Release()
        {
            var path = View._motionPaths.PathOf(Drawn);
            if (path != View._motionPaths.PathOf(_start)) View.MotionPathMoved?.Invoke(View, (_start.Effect, path));
        }
    }
}
