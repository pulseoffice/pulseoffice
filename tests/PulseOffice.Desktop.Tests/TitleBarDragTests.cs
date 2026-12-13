using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class TitleBarDragTests(HeadlessDesktopSession headless)
{
    private sealed class Chrome(bool takesPointer) : IWindowChrome
    {
        public MenuPlacement MenuPlacement => MenuPlacement.InTitleBar;

        public double LeadingInset => 8;

        public double TrailingInset => 0;

        public bool ShowsTitleText => true;

        public bool DrawsCaptionButtons => true;

        public bool DrawsWindowShadow => false;

        public bool MoveDragTakesPointer => takesPointer;
    }

    private Task With(bool takesPointer, Action<Window, Func<int>> check) => headless.Session.Dispatch(() =>
    {
        var bar = new TitleBar(new Chrome(takesPointer), new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));
        var window = new Window { Width = 900, Height = 120, Content = new StackPanel { Children = { bar } } };
        var moves = 0;
        bar.MoveDragStarting += (_, _) => moves++;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        check(window, () => moves);
        window.Close();
    }, CancellationToken.None);

    private static readonly Point Grip = new(400, 10);

    private static void Click(Window window)
    {
        window.MouseDown(Grip, MouseButton.Left);
        window.MouseUp(Grip, MouseButton.Left);
    }

    [Fact]
    public Task A_double_click_toggles_maximize_without_starting_a_move() => With(true, (window, moves) =>
    {
        Click(window);
        Click(window);

        Assert.Equal(WindowState.Maximized, window.WindowState);
        Assert.Equal(0, moves());
    });

    [Fact]
    public Task The_move_starts_once_the_pointer_has_travelled() => With(true, (window, moves) =>
    {
        window.MouseDown(Grip, MouseButton.Left);
        window.MouseMove(Grip + new Point(2, 1), RawInputModifiers.LeftMouseButton);
        Assert.Equal(0, moves());

        window.MouseMove(Grip + new Point(6, 1), RawInputModifiers.LeftMouseButton);
        window.MouseMove(Grip + new Point(20, 1), RawInputModifiers.LeftMouseButton);
        Assert.Equal(1, moves());
    });

    [Fact]
    public Task Elsewhere_the_move_still_starts_on_the_press() => With(false, (window, moves) =>
    {
        window.MouseDown(Grip, MouseButton.Left);

        Assert.Equal(1, moves());
    });
}
