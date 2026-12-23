using Avalonia;
using Avalonia.Media;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round344ShowToolsTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task Ink_stays_with_its_slide() => Session.Dispatch(() =>
    {
        var tools = new ShowPointerTools(new ShowInkPen(Color.FromRgb(255, 0, 0), "#FF0000"), point => new PulseOffice.Foundation.Units.DocumentPoint(new PulseOffice.Foundation.Units.Twip((int)point.X), new PulseOffice.Foundation.Units.Twip((int)point.Y)), () => 1);
        tools.Arrive(0);
        tools.Choose(ShowPointer.Pen);
        tools.Press(new Point(1, 1));
        tools.Release();
        Assert.Single(tools.Ink.Children);

        tools.Arrive(1);
        Assert.Empty(tools.Ink.Children);

        tools.Arrive(0);
        Assert.Single(tools.Ink.Children);
    }, CancellationToken.None);

    [Theory]
    [InlineData(1000, 6)]
    [InlineData(300, 3)]
    [InlineData(50, 2)]
    public void The_effect_picker_takes_only_the_columns_that_fit(double left, int columns) =>
        Assert.Equal(columns, AnimationPane.RoomFor(left, 100, 800).Columns);

    [Fact]
    public void The_effect_picker_stays_above_the_window_bottom() =>
        Assert.True(AnimationPane.RoomFor(500, 500, 700).Height <= 700 - 500);
}
