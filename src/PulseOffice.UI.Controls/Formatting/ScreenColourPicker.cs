using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.UI.Controls.Formatting;

public interface IScreenColourPicker
{
    Task<uint?> PickAsync(Visual anchor, Func<Visual, Point, uint?>? exact = null, Visual? cancelOn = null);

    void Cancel();
}

public sealed class ScreenColourPicker(IBitmapPixels pixels) : IScreenColourPicker
{
    private Session? _session;

    public Task<uint?> PickAsync(Visual anchor, Func<Visual, Point, uint?>? exact = null, Visual? cancelOn = null)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        Cancel();
        if (TopLevel.GetTopLevel(anchor) is not { } top) return Task.FromResult<uint?>(null);
        _session = new Session(this, top, exact, cancelOn);
        return _session.Result.Task;
    }

    public void Cancel() => _session?.End(null);

    public uint? Read(TopLevel top, Point point)
    {
        ArgumentNullException.ThrowIfNull(top);
        var scaling = top.RenderScaling;
        var size = new PixelSize(Math.Max(1, (int)Math.Ceiling(top.Bounds.Width * scaling)), Math.Max(1, (int)Math.Ceiling(top.Bounds.Height * scaling)));
        using var frame = new RenderTargetBitmap(size, new Vector(96 * scaling, 96 * scaling));
        frame.Render(top);
        var x = (int)(point.X * scaling);
        var y = (int)(point.Y * scaling);
        if (x < 0 || y < 0 || x >= size.Width || y >= size.Height) return null;
        var image = pixels.Read(frame);
        var offset = (y * image.Width + x) * 4;
        return (uint)(image.Pixels[offset + 2] << 16 | image.Pixels[offset + 1] << 8 | image.Pixels[offset]);
    }

    private sealed class Session
    {
        private readonly ScreenColourPicker _owner;
        private readonly TopLevel _top;
        private readonly Func<Visual, Point, uint?>? _exact;
        private readonly Cursor? _cursor;
        private readonly Visual? _cancelOn;

        public Session(ScreenColourPicker owner, TopLevel top, Func<Visual, Point, uint?>? exact, Visual? cancelOn)
        {
            _cancelOn = cancelOn;
            _owner = owner;
            _top = top;
            _exact = exact;
            _cursor = top.Cursor;
            top.Cursor = new Cursor(StandardCursorType.Cross);
            top.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            top.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel, handledEventsToo: true);
        }

        public TaskCompletionSource<uint?> Result { get; } = new();

        public void End(uint? colour)
        {
            _top.RemoveHandler(InputElement.PointerPressedEvent, OnPressed);
            _top.RemoveHandler(InputElement.KeyDownEvent, OnKey);
            _top.Cursor = _cursor;
            if (ReferenceEquals(_owner._session, this)) _owner._session = null;
            Result.TrySetResult(colour);
        }

        private void OnPressed(object? sender, PointerPressedEventArgs e)
        {
            e.Handled = true;
            var inside = _cancelOn is not null && e.Source is Visual pressed
                && (ReferenceEquals(pressed, _cancelOn) || Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(_cancelOn, pressed));
            if (inside || !e.GetCurrentPoint(_top).Properties.IsLeftButtonPressed)
            {
                End(null);
                return;
            }
            var point = e.GetPosition(_top);
            var exact = e.Source is Visual source && _exact is { } read ? read(source, e.GetPosition(source)) : null;
            End(exact ?? _owner.Read(_top, point));
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            End(null);
        }
    }
}
