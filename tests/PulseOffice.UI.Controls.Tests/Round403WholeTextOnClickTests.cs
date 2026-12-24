using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round403WholeTextOnClickTests
{
    [Fact]
    public Task After_a_rearm_the_next_click_in_the_focused_box_selects_the_whole_text_again() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new TextBox { Text = "A20:B23", Width = 120 };
        var clicks = new WholeTextOnClick(box);
        var window = new Window { Width = 300, Height = 100, Content = box };
        window.Show();
        box.Focus();
        box.SelectionStart = box.SelectionEnd = 3;
        Dispatcher.UIThread.RunJobs();

        clicks.Rearm();
        var point = box.TranslatePoint(new Point(box.Bounds.Width - 8, box.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, Avalonia.Input.MouseButton.Left);
        window.MouseUp(point, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((0, 7), (Math.Min(box.SelectionStart, box.SelectionEnd), Math.Max(box.SelectionStart, box.SelectionEnd)));
        window.Close();
    }, CancellationToken.None);
}
