using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

[Flags]
public enum CropEdges
{
    None = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8,
}

public sealed class PictureCropOverlay : PictureSurface
{
    private const double HandleSize = 9;
    private const double MinimumFraction = 0.02;

    private readonly Rect _full;
    private Rect _kept;
    private CropEdges _dragging;
    private Point _start;
    private Rect _startKept;
    private bool _finished;
    private readonly Matrix _toScreen;
    private readonly Matrix _toLocal;

    public PictureCropOverlay(Rect full, Rect kept, string automationName, double rotationDegrees = 0)
    {
        _full = full;
        _kept = kept;
        var pivot = kept.Center;
        _toScreen = Matrix.CreateTranslation(-pivot.X, -pivot.Y) * Matrix.CreateRotation(rotationDegrees * Math.PI / 180) * Matrix.CreateTranslation(pivot.X, pivot.Y);
        _toLocal = _toScreen.TryInvert(out var inverse) ? inverse : Matrix.Identity;
        Focusable = true;
        ClipToBounds = false;
        Cursor = new Cursor(StandardCursorType.Arrow);
        Avalonia.Automation.AutomationProperties.SetName(this, automationName);
    }

    public Rect Kept => _kept;

    public event EventHandler<bool>? Finished;

    public Point Local(Point screen) => screen.Transform(_toLocal);

    public CropEdges EdgesAt(Point point)
    {
        var edges = CropEdges.None;
        var reach = HandleSize;
        var insideX = point.X >= _kept.X - reach && point.X <= _kept.Right + reach;
        var insideY = point.Y >= _kept.Y - reach && point.Y <= _kept.Bottom + reach;
        if (!insideX || !insideY) return edges;
        edges |= Nearer(point.X, _kept.X, _kept.Right, reach, CropEdges.Left, CropEdges.Right);
        edges |= Nearer(point.Y, _kept.Y, _kept.Bottom, reach, CropEdges.Top, CropEdges.Bottom);
        return edges;
    }

    private static CropEdges Nearer(double at, double start, double end, double reach, CropEdges first, CropEdges second)
    {
        reach = Math.Min(reach, Math.Max(2, (end - start) / 3));
        var toStart = Math.Abs(at - start);
        var toEnd = Math.Abs(at - end);
        if (Math.Min(toStart, toEnd) > reach) return CropEdges.None;
        return toEnd < toStart || (toEnd == toStart && at > (start + end) / 2) ? second : first;
    }

    public void Drag(CropEdges edges, Rect from, Vector delta)
    {
        var minimumWidth = _full.Width * MinimumFraction;
        var minimumHeight = _full.Height * MinimumFraction;
        var left = from.X;
        var top = from.Y;
        var right = from.Right;
        var bottom = from.Bottom;
        if (edges.HasFlag(CropEdges.Left)) left = Math.Clamp(from.X + delta.X, _full.X, right - minimumWidth);
        if (edges.HasFlag(CropEdges.Right)) right = Math.Clamp(from.Right + delta.X, left + minimumWidth, _full.Right);
        if (edges.HasFlag(CropEdges.Top)) top = Math.Clamp(from.Y + delta.Y, _full.Y, bottom - minimumHeight);
        if (edges.HasFlag(CropEdges.Bottom)) bottom = Math.Clamp(from.Bottom + delta.Y, top + minimumHeight, _full.Bottom);
        _kept = new Rect(new Point(left, top), new Point(right, bottom));
        InvalidateVisual();
    }

    public void Finish(bool commit)
    {
        if (_finished) return;
        _finished = true;
        Finished?.Invoke(this, commit);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus(), Avalonia.Threading.DispatcherPriority.Input);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Enter) Finish(true);
        else if (e.Key == Key.Escape) Finish(false);
        else return;
        e.Handled = true;
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        Finish(true);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = Local(e.GetPosition(this));
        e.Handled = true;
        var edges = EdgesAt(point);
        if (edges == CropEdges.None)
        {
            if (!_kept.Contains(point)) Finish(true);
            else e.Pointer.Capture(this);
            return;
        }
        _dragging = edges;
        _start = point;
        _startKept = _kept;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = Local(e.GetPosition(this));
        if (_dragging != CropEdges.None) Drag(_dragging, _startKept, point - _start);
        else Cursor = new Cursor(CursorFor(EdgesAt(point)));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragging == CropEdges.None) return;
        _dragging = CropEdges.None;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var scrim = this.FindResource(Palette.Keys.Scrim) as IBrush;
        var accent = this.FindResource("PulseAccent") as IBrush;
        var surface = this.FindResource(Palette.Keys.Surface) as IBrush;
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        using var rotated = context.PushTransform(_toScreen);
        if (scrim is not null)
        {
            context.FillRectangle(scrim, new Rect(_full.TopLeft, new Point(_full.Right, _kept.Y)));
            context.FillRectangle(scrim, new Rect(new Point(_full.X, _kept.Bottom), _full.BottomRight));
            context.FillRectangle(scrim, new Rect(new Point(_full.X, _kept.Y), new Point(_kept.X, _kept.Bottom)));
            context.FillRectangle(scrim, new Rect(new Point(_kept.Right, _kept.Y), new Point(_full.Right, _kept.Bottom)));
        }
        if (accent is null) return;
        var pen = new Pen(accent, 1.5);
        context.DrawRectangle(null, new Pen(accent, 1, new DashStyle([3, 3], 0)), _full);
        context.DrawRectangle(null, pen, _kept);
        foreach (var point in HandlePoints())
            context.DrawRectangle(surface, pen, new Rect(point.X - HandleSize / 2, point.Y - HandleSize / 2, HandleSize, HandleSize));
    }

    private IEnumerable<Point> HandlePoints()
    {
        var middleX = _kept.X + _kept.Width / 2;
        var middleY = _kept.Y + _kept.Height / 2;
        yield return _kept.TopLeft;
        yield return new Point(middleX, _kept.Y);
        yield return _kept.TopRight;
        yield return new Point(_kept.Right, middleY);
        yield return _kept.BottomRight;
        yield return new Point(middleX, _kept.Bottom);
        yield return _kept.BottomLeft;
        yield return new Point(_kept.X, middleY);
    }

    private static StandardCursorType CursorFor(CropEdges edges) => edges switch
    {
        CropEdges.Left or CropEdges.Right => StandardCursorType.SizeWestEast,
        CropEdges.Top or CropEdges.Bottom => StandardCursorType.SizeNorthSouth,
        CropEdges.Left | CropEdges.Top => StandardCursorType.TopLeftCorner,
        CropEdges.Right | CropEdges.Top => StandardCursorType.TopRightCorner,
        CropEdges.Left | CropEdges.Bottom => StandardCursorType.BottomLeftCorner,
        CropEdges.Right | CropEdges.Bottom => StandardCursorType.BottomRightCorner,
        _ => StandardCursorType.Arrow,
    };
}
