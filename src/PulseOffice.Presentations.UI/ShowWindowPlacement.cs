using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.Presentations.UI;

public sealed class ShowWindowPlacement(int monitorIndex, bool windowed, bool withPresenter, IShowScreenChoice choice)
{
    private ShowScreenAssignment? _assignment;

    private WindowState Final => windowed ? WindowState.Normal : WindowState.FullScreen;

    public void Prepare(Window window)
    {
        window.WindowState = Final;
        if (!windowed) return;
        window.Width = 1024;
        window.Height = 576;
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    public void Place(Window window)
    {
        if (Assignment(window, window) is not { Show: { } index } || window.Screens.All is not { Count: > 0 } all || index >= all.Count) return;
        var bounds = all[index].Bounds;
        window.WindowState = WindowState.Normal;
        window.Position = bounds.Position;
        if (!windowed)
        {
            window.Width = bounds.Width;
            window.Height = bounds.Height;
        }

        window.WindowState = Final;
    }

    public void PlacePresenter(Window presenter, Window show)
    {
        if (Assignment(presenter, show) is not { Presenter: { } index } || presenter.Screens.All is not { Count: > 0 } all || index >= all.Count) return;
        var area = all[index].WorkingArea;
        presenter.WindowState = WindowState.Normal;
        presenter.Position = area.Position;
        presenter.WindowState = WindowState.Maximized;
    }

    private ShowScreenAssignment? Assignment(Window asking, Window show)
    {
        if (_assignment is not null) return _assignment;
        if (asking.Screens.All is not { Count: > 0 } all) return null;
        var home = asking.Screens.ScreenFromWindow(show) is { } current ? IndexOf(all, current) : -1;
        _assignment = choice.Choose([.. all.Select(screen => screen.IsPrimary)], home, monitorIndex, withPresenter);
        return _assignment;
    }

    private static int IndexOf(IReadOnlyList<Avalonia.Platform.Screen> screens, Avalonia.Platform.Screen screen)
    {
        for (var i = 0; i < screens.Count; i++)
            if (screens[i].Equals(screen) || screens[i].Bounds == screen.Bounds) return i;
        return -1;
    }
}
