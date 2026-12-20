using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Formatting;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ScreenColourPickerTests(HeadlessDesktopSession desktop)
{
    private static (Window Window, Border Canvas) Shown()
    {
        var canvas = new Border { Background = new SolidColorBrush(Color.FromRgb(0x20, 0x80, 0xC0)) };
        var window = new Window { Width = 120, Height = 80, Content = canvas };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, canvas);
    }

    [Fact]
    public Task A_click_anywhere_in_the_window_takes_the_rendered_colour() => desktop.Session.Dispatch(async () =>
    {
        var (window, canvas) = Shown();
        var picker = new ScreenColourPicker(new BitmapPixels());

        var picking = picker.PickAsync(canvas);
        window.MouseDown(new Point(60, 40), MouseButton.Left);

        Assert.Equal(0x2080C0u, await picking);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Escape_cancels_the_eyedropper() => desktop.Session.Dispatch(async () =>
    {
        var (window, canvas) = Shown();
        var picker = new ScreenColourPicker(new BitmapPixels());

        var picking = picker.PickAsync(canvas);
        window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window });

        Assert.Null(await picking);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
