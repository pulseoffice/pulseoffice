using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class MotionPathObjectTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class Stage : IDisposable
    {
        public Stage(string path)
        {
            var deck = new Presentation();
            deck.Master = new MasterFactory().CreateStandard(deck.Theme);
            Slide = new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank);
            deck.AddExisting(Slide);
            Slide.Add(new ObjectElement
            {
                Id = "box",
                Bounds = new(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(3), Twip.FromCentimeters(2)),
                Content = new ShapeObject { Id = "box", Shape = ShapeKind.Rectangle },
            });
            Slide.AddAnimation(new AnimationEffect { Id = "path", TargetId = "box", Category = AnimationCategory.MotionPath, Preset = MotionPathPresets.Custom, MotionPath = path });
            View = new SlideView(new SlideRenderer(new DrawingObjectRenderer(), new FakeTextCatalog())) { Deck = deck, Size = deck.Size, Editable = true, ShowsEveryMotionPath = true, Drawing = Drawing };
            View.MotionPathMoved += (_, moved) =>
            {
                Written = moved.Path;
                Slide.RemoveAnimation("path");
                Slide.AddAnimation(moved.Effect with { MotionPath = moved.Path });
            };
            View.Show(Slide);
            Window = new Window { Width = 1000, Height = 700, Content = View };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        public Slide Slide { get; }

        public DeckDrawingState Drawing { get; } = new();

        public SlideView View { get; }

        public Window Window { get; }

        public string? Written { get; private set; }

        public DrawnMotionPath Path => View.DrawnMotionPaths().Single();

        public void Drag(Point from, Point to)
        {
            Window.MouseDown(View.TranslatePoint(from, Window)!.Value, MouseButton.Left);
            Window.MouseMove(View.TranslatePoint(to, Window)!.Value);
            Window.MouseUp(View.TranslatePoint(to, Window)!.Value, MouseButton.Left);
        }

        public void Dispose() => Window.Close();
    }

    [Fact]
    public Task A_path_is_picked_by_its_line_and_moves_whole() => Session.Dispatch(() =>
    {
        using var stage = new Stage("M 0.2 0.2 L 0.4 0.2 L 0.4 0.5 E");
        var line = stage.Path.Points[1] + new Point(0, 60);
        var by = new Point(stage.Path.Slide.Width * 0.1, 0);

        stage.Drag(line, line + by);

        Assert.Equal("box", stage.View.SelectedElement?.Id);
        Assert.NotNull(stage.View.SelectedMotionPath);
        Assert.Equal("M 0.3 0.2 L 0.5 0.2 L 0.5 0.5 E", stage.Written);
        stage.View.SelectedElement = null;
        Assert.Null(stage.View.SelectedMotionPath);
    }, CancellationToken.None);

    [Fact]
    public Task Its_start_point_moves_and_its_handles_resize_and_turn_it() => Session.Dispatch(() =>
    {
        using var stage = new Stage("M 0.2 0.2 L 0.4 0.2 L 0.4 0.5 E");
        stage.View.SelectMotionPath("path");
        stage.Drag(stage.Path.Points[0], stage.Path.Points[0] + new Point(-40, 20));
        Assert.EndsWith("L 0.4 0.5 E", stage.Written, StringComparison.Ordinal);
        Assert.DoesNotContain("M 0.2 0.2", stage.Written, StringComparison.Ordinal);

        var overlay = new MotionPathOverlay(new MotionPaths(), new MotionPathGeometry());
        var before = overlay.Box(stage.Path)!.Value;
        stage.Drag(new Point(before.Right, before.CentreY), new Point(before.Right + 50, before.CentreY));
        var after = overlay.Box(stage.Path)!.Value;
        Assert.Equal((before.X, before.Width + 50, before.Height), (after.X, after.Width, after.Height), new Near());

        stage.Drag(new Point(after.CentreX, after.Y - 22), new Point(after.Right + 100, after.CentreY));
        var turned = overlay.Box(stage.Path)!.Value;
        Assert.Equal((after.CentreX, after.Height, after.Width), (turned.CentreX, turned.Width, turned.Height), new Near());
    }, CancellationToken.None);

    [Fact]
    public Task Its_points_are_edited_like_those_of_a_curve() => Session.Dispatch(() =>
    {
        using var stage = new Stage("M 0.2 0.2 L 0.4 0.2 L 0.4 0.5 E");
        stage.View.SelectMotionPath("path");
        stage.Drawing.ToggleEditingPoints();
        var corner = stage.Path.Points[1];

        stage.Drag(corner, corner + new Point(0, stage.Path.Slide.Height * 0.1));

        Assert.Equal("M 0.2 0.2 L 0.4 0.3 L 0.4 0.5 E", stage.Written);
        Assert.Equal(new PathHandle(0, 1, PathHandlePart.Node), stage.Drawing.Handle);
    }, CancellationToken.None);

    [Fact]
    public Task A_press_inside_its_object_takes_the_object() => Session.Dispatch(() =>
    {
        using var stage = new Stage("M 0 0 L 0.4 0.2 E");
        var centre = stage.View.BoundsOf(stage.Slide.Find("box")!).Center;

        stage.Drag(centre, centre + new Point(1, 1));

        Assert.Equal("box", stage.View.SelectedElement?.Id);
        Assert.Null(stage.View.SelectedMotionPath);
    }, CancellationToken.None);

    private sealed class Near : IEqualityComparer<(double, double, double)>
    {
        public bool Equals((double, double, double) x, (double, double, double) y) =>
            Math.Abs(x.Item1 - y.Item1) < 1 && Math.Abs(x.Item2 - y.Item2) < 1 && Math.Abs(x.Item3 - y.Item3) < 1;

        public int GetHashCode((double, double, double) obj) => 0;
    }
}
