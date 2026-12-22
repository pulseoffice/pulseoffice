using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;

namespace PulseOffice.Presentations.UI;

public enum ShowPointer { None, Pen, Laser }

public sealed class ShowPointerTools
{
    private readonly IBrush _brush;
    private readonly Ellipse _laser = new() { Width = 18, Height = 18, IsVisible = false, IsHitTestVisible = false };
    private Polyline? _stroke;
    private readonly Dictionary<int, List<Control>> _inkBySlide = [];
    private int? _slide;

    public ShowPointerTools(IBrush brush)
    {
        _brush = brush ?? throw new ArgumentNullException(nameof(brush));
        _laser.Fill = brush;
        LaserLayer = new Canvas { IsHitTestVisible = false, ZIndex = 10, Children = { _laser } };
    }

    public event EventHandler? Changed;

    public Canvas Ink { get; } = new() { IsHitTestVisible = false, ZIndex = 10 };

    public Canvas LaserLayer { get; }

    public ShowPointer Tool { get; private set; }

    public Cursor Cursor => Tool == ShowPointer.None ? Cursor.Default : new Cursor(StandardCursorType.Cross);

    public void Choose(ShowPointer tool)
    {
        Tool = Tool == tool ? ShowPointer.None : tool;
        _laser.IsVisible = false;
        _stroke = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Erase()
    {
        Ink.Children.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Arrive(int slideIndex)
    {
        if (_slide == slideIndex) return;
        if (_slide is { } left) _inkBySlide[left] = [.. Ink.Children];
        Ink.Children.Clear();
        _stroke = null;
        _slide = slideIndex;
        if (_inkBySlide.TryGetValue(slideIndex, out var kept)) Ink.Children.AddRange(kept);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Press(Point at)
    {
        if (Tool == ShowPointer.Pen)
        {
            _stroke = new Polyline
            {
                Stroke = _brush,
                StrokeThickness = 3,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Points = new Points { at },
            };
            Ink.Children.Add(_stroke);
        }
        return Tool != ShowPointer.None;
    }

    public bool Move(Point at, bool pressed)
    {
        if (Tool == ShowPointer.Laser)
        {
            Canvas.SetLeft(_laser, at.X - _laser.Width / 2);
            Canvas.SetTop(_laser, at.Y - _laser.Height / 2);
            _laser.IsVisible = true;
            return true;
        }
        if (Tool == ShowPointer.Pen && _stroke is { } stroke && pressed) stroke.Points = new Points(stroke.Points) { at };
        return false;
    }

    public void Release() => _stroke = null;
}
