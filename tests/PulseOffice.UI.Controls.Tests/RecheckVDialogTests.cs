using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RecheckVDialogTests
{
    private readonly TextCatalog _texts = new(UiLanguage.English);

    private static void Pump(Window window)
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class Growing : UserControl, IDialogFooterOwner
    {
        public Control? Footer { get; } = new DialogFooter().WithCancel("Cancel", () => { });
    }

    [Theory]
    [InlineData(700, true)]
    [InlineData(3000, true)]
    [InlineData(3000, false)]
    public Task A_dialog_that_grows_keeps_its_footer_inside_the_window(double grown, bool direct) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new DialogHost();
        host.Use(new IconCatalog(), _texts);
        var window = new Window { Width = 1000, Height = 800, Content = host };
        window.Show();
        try
        {
            var body = new Border { Height = 200 };
            var content = new Growing { Content = new PulseOffice.UI.Controls.Dialogs.DialogScroller(body) };
            _ = host.ShowAsync<object>(content, new DialogOptions { TitleKey = "prompt.confirm" });
            Pump(window);
            var opened = host.PinnedTop;
            if (!direct)
            {
                body.Height = 560;
                Pump(window);
            }
            body.Height = grown;
            Pump(window);

            var footer = content.Footer!;
            var bottom = footer.TranslatePoint(new Point(0, footer.Bounds.Height), host)!.Value.Y;
            Assert.True(opened > 100);
            Assert.True(bottom <= host.Bounds.Height, $"{bottom} > {host.Bounds.Height}");
            var shell = footer.GetVisualAncestors().OfType<ScrollViewer>().Last();
            Assert.True(shell.Extent.Height <= shell.Viewport.Height + 0.5, $"{shell.Extent.Height} > {shell.Viewport.Height}");
        }
        finally
        {
            window.Close();
        }
        return Task.CompletedTask;
    }, CancellationToken.None);
}
