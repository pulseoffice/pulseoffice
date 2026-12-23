using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382WholeTextOnClickTests
{
    [Fact]
    public Task A_click_into_the_box_selects_its_whole_text_and_a_second_click_keeps_the_caret() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new TextBox { Text = "A2:D6", Width = 120 };
        _ = new WholeTextOnClick(box);
        var other = new Button { Content = "x" };
        var window = new Window { Width = 300, Height = 100, Content = new StackPanel { Children = { other, box } } };
        window.Show();
        other.Focus();
        Dispatcher.UIThread.RunJobs();

        var point = box.TranslatePoint(new Point(10, box.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, Avalonia.Input.MouseButton.Left);
        window.MouseUp(point, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((0, 5), (Math.Min(box.SelectionStart, box.SelectionEnd), Math.Max(box.SelectionStart, box.SelectionEnd)));

        box.SelectionStart = box.SelectionEnd = 2;
        var later = box.TranslatePoint(new Point(box.Bounds.Width - 8, box.Bounds.Height / 2), window)!.Value;
        window.MouseDown(later, Avalonia.Input.MouseButton.Left);
        window.MouseUp(later, Avalonia.Input.MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((2, 2), (box.SelectionStart, box.SelectionEnd));
        window.Close();
    }, CancellationToken.None);
}
