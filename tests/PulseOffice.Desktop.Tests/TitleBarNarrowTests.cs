using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class TitleBarNarrowTests(HeadlessDesktopSession headless)
{
    private sealed class DrawnChrome : IWindowChrome
    {
        public MenuPlacement MenuPlacement => MenuPlacement.InTitleBar;
        public double LeadingInset => 8;
        public double TrailingInset => 0;
        public bool ShowsTitleText => true;
        public bool DrawsCaptionButtons => true;
        public bool DrawsWindowShadow => false;
    }

    [Theory]
    [InlineData(736)]
    [InlineData(420)]
    public Task The_command_search_never_overlaps_the_caption_buttons(double width) => headless.Session.Dispatch(() =>
    {
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var bar = new TitleBar(new DrawnChrome(), texts);
        bar.MenuHost.Children.Add(new Border { Width = 300, Height = 20 });
        bar.TitleHost.Children.Add(new TextBlock { Text = "A rather long document name.ods" });
        bar.UseCommandSearch(null, "titlebar.minimize", "Ctrl+Shift+P", () => { });
        var window = new Window { Width = width, Height = 120, Content = new StackPanel { Children = { bar } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var minimize = bar.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("caption"));
        var captionsLeft = minimize.TranslatePoint(default, window)!.Value.X;
        Assert.Equal(width - 3 * 46, captionsLeft, 1);
        var search = bar.CommandSearch!;
        if (search.IsEffectivelyVisible)
            Assert.True(search.TranslatePoint(new Point(search.Bounds.Width, 0), window)!.Value.X <= captionsLeft + 0.5);
        Assert.True(bar.MenuHost.TranslatePoint(new Point(bar.MenuHost.Bounds.Width, 0), window)!.Value.X <= captionsLeft + 0.5);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Escape_leaves_full_screen_only_when_nothing_consumed_it() => headless.Session.Dispatch(() =>
    {
        var escape = new FullScreenEscape(new FullScreenMode());
        var window = new Window { WindowState = WindowState.FullScreen };

        Assert.False(escape.TryLeave(window, new KeyEventArgs { Key = Key.Escape, Handled = true }));
        Assert.Equal(WindowState.FullScreen, window.WindowState);
        Assert.False(escape.TryLeave(window, new KeyEventArgs { Key = Key.Escape, KeyModifiers = KeyModifiers.Shift }));
        var e = new KeyEventArgs { Key = Key.Escape };
        Assert.True(escape.TryLeave(window, e));
        Assert.True(e.Handled);
        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.False(escape.TryLeave(window, new KeyEventArgs { Key = Key.Escape }));
    }, CancellationToken.None);
}
