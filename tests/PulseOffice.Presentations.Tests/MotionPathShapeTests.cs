using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class MotionPathShapeTests
{
    private readonly MotionPaths _paths = new();
    private readonly MotionPathGeometry _geometry = new();

    private static AnimationEffect Along(string path) => new() { Id = "e", TargetId = "a", Category = AnimationCategory.MotionPath, Preset = MotionPathPresets.Custom, MotionPath = path };

    [Theory]
    [InlineData("M 0 0 L 0.25 0.1 E")]
    [InlineData("M 0.1 0 C 0.2 0.1 0.3 0.1 0.4 0 L 0.5 0.5 E")]
    [InlineData("M 0 0 L 0.1 0.1 L -0.1 0.1 L 0 0 Z E")]
    public void A_path_is_written_as_it_was_read(string path) => Assert.Equal(path, _paths.Text(_paths.Shape(Along(path))));

    [Fact]
    public void Relative_commands_are_followed_and_a_closed_path_returns_to_its_start()
    {
        var points = _paths.Points(Along("m 0.1 0.1 l 0.1 0 l 0 0.1 z"));

        Assert.Equal(new[] { (0.1, 0.1), (0.2, 0.1), (0.2, 0.2), (0.1, 0.1) }, points.Select(point => (Math.Round(point.X, 6), Math.Round(point.Y, 6))));
    }

    [Fact]
    public void Curves_stay_curves_when_a_path_is_reversed()
    {
        Assert.Equal("M 0.4 0 C 0.3 0.1 0.2 0.1 0 0 E", _paths.Reversed(Along("M 0 0 C 0.2 0.1 0.3 0.1 0.4 0 E")));
    }

    [Fact]
    public void An_unreadable_path_falls_back_to_the_preset()
    {
        Assert.Equal(2, _paths.Points(Along("nonsense")).Count);
    }

    [Fact]
    public void Either_end_moves_while_the_other_stays()
    {
        var shape = _paths.Shape(Along("M 0 0 C 0.2 0.1 0.3 0.1 0.4 0 E"));

        var moved = _geometry.EndingAt(shape, MotionPathEnd.Start, new ShapePoint(0.1, 0.2), 16.0 / 9);

        Assert.Equal((0.1, 0.2), (Math.Round(_geometry.End(moved, MotionPathEnd.Start).X, 6), Math.Round(_geometry.End(moved, MotionPathEnd.Start).Y, 6)));
        Assert.Equal(_geometry.End(shape, MotionPathEnd.Finish), _geometry.End(moved, MotionPathEnd.Finish));
    }

    [Fact]
    public void A_turn_keeps_lengths_on_the_slide_and_a_fit_takes_the_box()
    {
        var shape = _paths.Shape(Along("M 0 0 L 0.2 0 L 0.2 0.1 E"));

        var turned = _geometry.Bounds(_geometry.Turned(shape, 90, 2));
        var fitted = _geometry.Bounds(_geometry.Fitted(shape, new PathBounds(0.5, 0.5, 0.1, 0.3)));

        Assert.Equal((0.05, 0.4), (Math.Round(turned.Width, 6), Math.Round(turned.Height, 6)));
        Assert.Equal((0.5, 0.5, 0.1, 0.3), (Math.Round(fitted.X, 6), Math.Round(fitted.Y, 6), Math.Round(fitted.Width, 6), Math.Round(fitted.Height, 6)));
    }
}
