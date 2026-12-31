using Avalonia.Input;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckPathKeys(DeckViewState state, IDeckDrawingState drawing, IPathEditing editing, IMotionPathGeometry geometry, IObjectNudgeKeys nudges)
{
    private const double SmallestSide = 0.005;

    private readonly SlideView _canvas = state.Canvas;

    public bool KeyDown(KeyEventArgs e, NudgeSteps steps)
    {
        if (state.Current is null) return false;
        var plain = e.KeyModifiers == KeyModifiers.None;
        var handled = e.Key switch
        {
            Key.Tab when e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift => Cycle(backwards: !plain),
            Key.Escape when plain && _canvas.SelectedMotionPath is not null => Leave(),
            Key.Enter or Key.F2 when plain && _canvas.SelectedMotionPath is not null && !state.Actions.IsReadOnly => TogglePoints(),
            Key.Delete or Key.Back when !state.Actions.IsReadOnly => Delete(),
            _ => nudges.Read(PulseOffice.Foundation.Modules.ModuleKind.Presentations, e.Key, e.KeyModifiers) is { } nudge && Nudge(nudge, steps),
        };
        if (handled) e.Handled = true;
        return handled;
    }

    public bool Nudge(ObjectNudge nudge, NudgeSteps steps)
    {
        if (state.Actions.IsReadOnly) return false;
        var (across, down) = nudge.Distance(steps);
        if (_canvas.PathInEditing() is { } edited && Valid(edited.Path, drawing.Handle) && !nudge.Resizes)
        {
            var from = Place(edited.Path, drawing.Handle);
            edited.Commit(editing.Move(edited.Path, drawing.Handle, new ShapePoint(from.X + across * _canvas.Scale / edited.Frame.Width, from.Y + down * _canvas.Scale / edited.Frame.Height)));
            return true;
        }
        if (_canvas.SelectedMotionPath is not { } path || state.Target?.MotionPath() is not { } selected) return false;
        var (x, y) = (across * _canvas.Scale / path.Slide.Width, down * _canvas.Scale / path.Slide.Height);
        selected.Commit(nudge.Resizes ? Resized(path.Shape, x, y, path.Slide.Width / path.Slide.Height) : geometry.Moved(path.Shape, x, y));
        return true;
    }

    private FreeformPath Resized(FreeformPath shape, double across, double down, double aspect)
    {
        if (geometry.IsStraight(shape))
        {
            var end = geometry.End(shape, MotionPathEnd.Finish);
            return geometry.EndingAt(shape, MotionPathEnd.Finish, new ShapePoint(end.X + across, end.Y + down), aspect);
        }
        var bounds = geometry.Bounds(shape);
        return geometry.Fitted(shape, bounds with { Width = Math.Max(SmallestSide, bounds.Width + across), Height = Math.Max(SmallestSide, bounds.Height + down) });
    }

    private bool Leave()
    {
        _canvas.SelectMotionPath(null);
        return true;
    }

    private bool TogglePoints()
    {
        drawing.ToggleEditingPoints();
        if (_canvas.PathInEditing() is not null) drawing.Handle = new PathHandle(0, 0, PathHandlePart.Node);
        return true;
    }

    private bool Delete()
    {
        if (_canvas.PathInEditing() is { } edited && Valid(edited.Path, drawing.Handle))
        {
            var shorter = editing.DeleteNode(edited.Path, drawing.Handle with { Part = PathHandlePart.Node });
            drawing.Handle = PathHandle.None;
            edited.Commit(shorter);
            return true;
        }
        if (_canvas.SelectedMotionPath is null || state.Target?.MotionPath() is not { } selected) return false;
        selected.Delete();
        return true;
    }

    private bool Cycle(bool backwards)
    {
        if (_canvas.PathInEditing() is { } edited)
        {
            drawing.Handle = Next(edited.Path, drawing.Handle, backwards);
            return true;
        }
        if (_canvas.Selection.Count != 1 || state.Options.TableCells is not null || state.Current is not { } slide) return false;
        var chosen = _canvas.SelectedMotionPath?.Effect.Id;
        if (backwards && chosen is null) return false;
        var ids = slide.Animations.Where(effect => effect.Category == AnimationCategory.MotionPath && effect.TargetId == _canvas.Selection[0].Id).Select(effect => effect.Id).ToList();
        var at = chosen is null ? -1 : ids.IndexOf(chosen);
        var next = at + (backwards ? -1 : 1);
        if (next >= ids.Count) return false;
        _canvas.SelectMotionPath(next < 0 ? null : ids[next]);
        return true;
    }

    private PathHandle Next(FreeformPath path, PathHandle current, bool backwards)
    {
        var handles = path.Figures.SelectMany((figure, f) => figure.Nodes.SelectMany((node, n) => Handles(f, n, node))).ToList();
        var at = handles.IndexOf(current);
        if (at < 0) return backwards ? handles[^1] : handles[0];
        return handles[(at + (backwards ? handles.Count - 1 : 1)) % handles.Count];
    }

    private IEnumerable<PathHandle> Handles(int figure, int index, PathNode node)
    {
        yield return new PathHandle(figure, index, PathHandlePart.Node);
        if (node.Before is not null) yield return new PathHandle(figure, index, PathHandlePart.Before);
        if (node.After is not null) yield return new PathHandle(figure, index, PathHandlePart.After);
    }

    private bool Valid(FreeformPath path, PathHandle handle) =>
        handle.Exists && handle.Figure < path.Figures.Count && handle.Node < path.Figures[handle.Figure].Nodes.Count;

    private ShapePoint Place(FreeformPath path, PathHandle handle)
    {
        var node = path.Figures[handle.Figure].Nodes[handle.Node];
        return handle.Part switch
        {
            PathHandlePart.Before => node.Before ?? node.Point,
            PathHandlePart.After => node.After ?? node.Point,
            _ => node.Point,
        };
    }
}
