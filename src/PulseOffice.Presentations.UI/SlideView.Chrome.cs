using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed partial class SlideView
{
    private const double SnapReach = 8;

    private ChromeKind? _chromeKind;

    public ISlideChromePlaces ChromePlaces { get; init; } = new SlideChromePlaces();

    public event EventHandler? ChromeSelected;

    public event EventHandler<(ChromeKind Kind, DocumentRect Bounds)>? ChromeMoved;

    public ChromeKind? SelectedChrome => Editable && _chromeKind is { } kind && _selection.Count == 0 && Chrome.TextOf(kind) is not null ? kind : null;

    public IReadOnlyList<ChromeKind> ShownChrome() => Editable && Slide is not null ? [.. ChromePlaces.Kinds.Where(kind => Chrome.TextOf(kind) is not null)] : [];

    public void SelectChrome(ChromeKind? kind)
    {
        if (kind is not null && _selection.Count > 0) ClearSelection();
        if (_chromeKind == kind) return;
        _chromeKind = kind;
        ChromeSelected?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    public bool PickChrome(Point point)
    {
        SelectChrome(ChromeAt(point));
        return SelectedChrome is not null;
    }

    public Rect BoundsOf(ChromeKind kind) => Slide is { } slide ? BoundsOf(ChromePlaces.Of(EffectiveMaster, slide, kind, Size).Bounds) : default;

    private ChromeKind? ChromeAt(Point point) =>
        ShownChrome().Reverse().Where(kind => BoundsOf(kind).Contains(point)).Select(kind => (ChromeKind?)kind).FirstOrDefault();

    private PulseOffice.UI.Controls.Shapes.FrameScene ChromeFrame(ObjectBox box) => new(box, 0, _frameAccent) { Turns = false };

    private bool PressChrome(Point point, PointerPressedEventArgs e)
    {
        var handle = SelectedChrome is { } chosen ? _frame.HandleAt(ChromeFrame(ToBox(BoundsOf(chosen))), point) : ObjectHandle.None;
        if (handle is ObjectHandle.None or ObjectHandle.Body)
        {
            handle = ObjectHandle.Body;
            if (!PickChrome(point)) return false;
        }
        _gesture = new ChromeGesture(this, SelectedChrome!.Value, handle, point);
        e.Pointer.Capture(this);
        e.Handled = true;
        return true;
    }

    private void DrawChromeFrame(DrawingContext context)
    {
        if (SelectedChrome is not { } kind) return;
        var box = _gesture is ChromeGesture dragging ? dragging.Preview : ToBox(BoundsOf(kind));
        _frame.Draw(context, ChromeFrame(box));
    }

    private sealed class ChromeGesture(SlideView view, ChromeKind kind, ObjectHandle handle, Point origin) : CanvasGesture(view)
    {
        private readonly ObjectTransformSession _session = view._manipulator.Begin(handle, view.ToBox(view.BoundsOf(kind)), 0);

        public ObjectBox Preview => _session.Preview;

        public override void Move(Point point, KeyModifiers modifiers)
        {
            _session.Track(point.X - origin.X, point.Y - origin.Y, point.X, point.Y, modifiers.HasFlag(KeyModifiers.Shift));
            if (!modifiers.HasFlag(KeyModifiers.Alt) && View.Grid is { } grid)
            {
                var (verticals, horizontals) = View.SnapLines(grid);
                _session.Settle(View._snapping.Snap(_session, new SnapLines(verticals, horizontals), SnapReach));
            }
            View.InvalidateVisual();
        }

        public override void Release()
        {
            _session.Settle(_session.Preview.Normalized());
            if (_session.Moved(0.5)) View.ChromeMoved?.Invoke(View, (kind, View.ToRect(_session.Preview)));
        }
    }
}
