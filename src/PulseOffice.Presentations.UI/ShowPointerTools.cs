using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations.UI;

public enum ShowPointer { None, Pen, Laser, Highlighter }

public sealed record ShowInkPen(Color Color, string ColorHex);

public sealed class ShowPointerTools
{
    private const double PenThickness = 3;
    private const double HighlighterThickness = 18;
    private const double HighlighterOpacity = 0.4;
    private const string HighlighterHex = "#FFE600";

    private readonly ShowInkPen _pen;
    private readonly IBrush _penBrush;
    private readonly IBrush _highlighterBrush;
    private readonly Func<Point, DocumentPoint?> _toSlide;
    private readonly Func<double> _scale;
    private readonly Ellipse _laser = new() { Width = 18, Height = 18, IsVisible = false, IsHitTestVisible = false };
    private Polyline? _stroke;
    private List<DocumentPoint>? _points;
    private readonly Dictionary<int, List<Control>> _inkBySlide = [];
    private readonly Dictionary<int, List<ShowInkStroke>> _strokesBySlide = [];
    private int? _slide;

    public ShowPointerTools(ShowInkPen pen, Func<Point, DocumentPoint?> toSlide, Func<double> scale)
    {
        _pen = pen ?? throw new ArgumentNullException(nameof(pen));
        _toSlide = toSlide ?? throw new ArgumentNullException(nameof(toSlide));
        _scale = scale ?? throw new ArgumentNullException(nameof(scale));
        _penBrush = new SolidColorBrush(pen.Color);
        _highlighterBrush = new SolidColorBrush(Color.TryParse(HighlighterHex, out var yellow) ? yellow : pen.Color, HighlighterOpacity);
        _laser.Fill = _penBrush;
        LaserLayer = new Canvas { IsHitTestVisible = false, ZIndex = 10, Children = { _laser } };
    }

    public event EventHandler? Changed;

    public Canvas Ink { get; } = new() { IsHitTestVisible = false, ZIndex = 10 };

    public Canvas LaserLayer { get; }

    public ShowPointer Tool { get; private set; }

    public Cursor Cursor => Tool == ShowPointer.None ? Cursor.Default : new Cursor(StandardCursorType.Cross);

    public bool HasInk => _strokesBySlide.Values.Any(strokes => strokes.Count > 0);

    public void Choose(ShowPointer tool)
    {
        Tool = Tool == tool ? ShowPointer.None : tool;
        _laser.IsVisible = false;
        Release();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Erase()
    {
        Ink.Children.Clear();
        if (_slide is { } slide) _strokesBySlide.Remove(slide);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Arrive(int slideIndex)
    {
        if (_slide == slideIndex) return;
        Release();
        if (_slide is { } left) _inkBySlide[left] = [.. Ink.Children];
        Ink.Children.Clear();
        _slide = slideIndex;
        if (_inkBySlide.TryGetValue(slideIndex, out var kept)) Ink.Children.AddRange(kept);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyDictionary<int, IReadOnlyList<ShowInkStroke>> Strokes()
    {
        Release();
        return _strokesBySlide.Where(entry => entry.Value.Count > 0).ToDictionary(entry => entry.Key, entry => (IReadOnlyList<ShowInkStroke>)[.. entry.Value]);
    }

    public bool Press(Point at)
    {
        if (Tool is ShowPointer.Pen or ShowPointer.Highlighter)
        {
            var highlighter = Tool == ShowPointer.Highlighter;
            _stroke = new Polyline
            {
                Stroke = highlighter ? _highlighterBrush : _penBrush,
                StrokeThickness = highlighter ? HighlighterThickness : PenThickness,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Points = new Points { at },
            };
            _points = [];
            Track(at);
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
        if (Tool is ShowPointer.Pen or ShowPointer.Highlighter && _stroke is { } stroke && pressed)
        {
            stroke.Points = new Points(stroke.Points) { at };
            Track(at);
        }
        return false;
    }

    public void Release()
    {
        if (_stroke is { } stroke && _points is { Count: > 0 } points && _slide is { } slide && _scale() is var scale && scale > 0)
        {
            var highlighter = ReferenceEquals(stroke.Stroke, _highlighterBrush);
            var recorded = new ShowInkStroke(points, highlighter ? HighlighterHex : _pen.ColorHex,
                new Twip((int)Math.Max(1, Math.Round(stroke.StrokeThickness / scale))), highlighter ? HighlighterOpacity : 1);
            if (!_strokesBySlide.TryGetValue(slide, out var strokes)) _strokesBySlide[slide] = strokes = [];
            strokes.Add(recorded);
        }
        _stroke = null;
        _points = null;
    }

    private void Track(Point at)
    {
        if (_toSlide(at) is { } point) _points?.Add(point);
    }
}
