using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class TileKeyboard(Control surface, IReadOnlyList<Control> tiles)
{
    private int _initial;

    public void Attach(int initial)
    {
        if (tiles.Count == 0) return;
        _initial = Math.Clamp(initial, 0, tiles.Count - 1);
        surface.Focusable = true;
        surface.AttachedToVisualTree += (_, _) =>
        {
            if (TopLevel.GetTopLevel(surface) is not Avalonia.Controls.Primitives.PopupRoot) return;
            Dispatcher.UIThread.Post(() => surface.Focus(), DispatcherPriority.Input);
        };
        surface.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers != KeyModifiers.None || Move(e.Key) is not { } next) return;
            next.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    public Control? Move(Key key)
    {
        var index = tiles.ToList().FindIndex(tile => tile.IsFocused);
        if (index < 0) return key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End ? tiles[_initial] : null;
        return key switch
        {
            Key.Left => tiles[Math.Max(0, index - 1)],
            Key.Right => tiles[Math.Min(tiles.Count - 1, index + 1)],
            Key.Home => tiles[0],
            Key.End => tiles[^1],
            Key.Up => Vertical(index, -1),
            Key.Down => Vertical(index, 1),
            _ => null,
        };
    }

    private Control Vertical(int index, int direction)
    {
        var from = Centre(tiles[index]);
        Control? best = null;
        var bestScore = double.MaxValue;
        foreach (var tile in tiles)
        {
            var centre = Centre(tile);
            var rise = (centre.Y - from.Y) * direction;
            if (rise <= 1) continue;
            var score = rise * 4 + Math.Abs(centre.X - from.X);
            if (score >= bestScore) continue;
            bestScore = score;
            best = tile;
        }
        return best ?? tiles[index];
    }

    private Point Centre(Control tile) =>
        tile.TranslatePoint(new Point(tile.Bounds.Width / 2, tile.Bounds.Height / 2), surface) ?? default;
}
