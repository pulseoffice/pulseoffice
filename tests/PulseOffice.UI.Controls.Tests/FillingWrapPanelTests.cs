using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FillingWrapPanelTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Theory]
    [InlineData(400, 220, 1)]
    [InlineData(245, 65, 1)]
    [InlineData(200, 110, 2)]
    [InlineData(120, 120, 3)]
    public Task The_filling_control_takes_the_rest_and_the_others_wrap_without_overlapping(double width, double filling, int lines) => Session.Dispatch(() =>
    {
        var label = new Border { Width = 80, Height = 20 };
        var field = new Border { MinWidth = 60, Height = 20 };
        var choice = new Border { Width = 80, Height = 20 };
        var panel = new FillingWrapPanel { Filling = field, Spacing = 10, LineSpacing = 5, Children = { label, field, choice } };
        var window = new Window { Width = 600, Height = 300, Content = new Border { Width = width, Child = panel } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Rect[] places = [label.Bounds, field.Bounds, choice.Bounds];
        Assert.Equal(filling, field.Bounds.Width, 1);
        Assert.Equal(lines, places.Select(place => place.Y).Distinct().Count());
        Assert.All(places, place => Assert.True(place.Right <= width + 0.5));
        Assert.False(places[0].Intersects(places[1]) || places[1].Intersects(places[2]) || places[0].Intersects(places[2]));
        window.Close();
    }, TestContext.Current.CancellationToken);
}
