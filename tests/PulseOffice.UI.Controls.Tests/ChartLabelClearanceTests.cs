using Avalonia;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public class ChartLabelClearanceTests
{
    private readonly ChartLabelLayout _layout = new();

    [Fact]
    public void A_column_label_moves_above_the_error_bar_cap()
    {
        var label = new ChartDataLabel(new Point(50, 100), 5) { Base = new Point(50, 200), Tip = new Point(50, 100) };
        var whisker = new Rect(47, 80, 6, 40);

        var origin = _layout.Clear(label, new Point(40, 86), new Size(20, 12), [whisker]);

        Assert.True(origin.Y + 12 <= whisker.Top);
        Assert.Equal(40, origin.X);
    }

    [Fact]
    public void A_bar_label_moves_right_of_the_error_bar_and_a_clear_label_stays()
    {
        var label = new ChartDataLabel(new Point(100, 50), 5) { Base = new Point(0, 50), Tip = new Point(100, 50) };
        var whisker = new Rect(90, 47, 30, 6);

        Assert.True(_layout.Clear(label, new Point(102, 44), new Size(20, 12), [whisker]).X >= whisker.Right);
        Assert.Equal(new Point(10, 10), _layout.Clear(label, new Point(10, 10), new Size(20, 12), [whisker]));
    }
}
