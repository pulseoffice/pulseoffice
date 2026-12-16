using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class BatteryU1NarrowFooterTests
{
    [Fact]
    public Task Footer_buttons_wrap_inside_a_narrow_side_panel() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var footer = new DialogFooter()
            .WithCancel("Annulla", () => { })
            .WithAction("Indietro", () => { })
            .WithAction("Avanti", () => { }, primary: true);
        var window = new Window { Width = 256, Height = 200, Content = footer };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        foreach (var button in footer.GetVisualDescendants().OfType<Button>())
            Assert.True(button.TranslatePoint(new Point(button.Bounds.Width, 0), window) is { X: <= 256.5 }, $"{button.Content} runs past the edge");
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
