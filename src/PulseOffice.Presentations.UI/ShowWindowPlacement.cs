using Avalonia.Controls;

namespace PulseOffice.Presentations.UI;

public sealed class ShowWindowPlacement(int monitorIndex, bool windowed)
{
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
        if (monitorIndex < 0 || window.Screens.All is not { Count: > 0 } all || monitorIndex >= all.Count) return;
        var bounds = all[monitorIndex].Bounds;
        window.WindowState = WindowState.Normal;
        window.Position = bounds.Position;
        if (!windowed)
        {
            window.Width = bounds.Width;
            window.Height = bounds.Height;
        }

        window.WindowState = Final;
    }
}
