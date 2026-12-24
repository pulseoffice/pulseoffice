using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round401ShowAndEditorTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static (Presentation Deck, Slide Slide, ObjectElement Box) Deck()
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var slide = new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank);
        deck.AddExisting(slide);
        var box = new ObjectElement
        {
            Id = "box",
            Bounds = new(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(4), Twip.FromCentimeters(3)),
            Content = new ShapeObject { Id = "box", Shape = ShapeKind.Rectangle },
        };
        new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog()).InsertObject(slide, box);
        return (deck, slide, box);
    }

    [Fact]
    public Task A_show_click_hits_a_shape_where_its_motion_put_it_and_skips_hidden_shapes() => Session.Dispatch(() =>
    {
        var (deck, slide, box) = Deck();
        var view = new SlideView(new SlideRenderer(new DrawingObjectRenderer(), new FakeTextCatalog())) { Deck = deck, Size = deck.Size };
        view.Show(slide);
        var window = new Window { Width = 900, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var home = view.BoundsOf(box).Center;
        var shift = view.BoundsOf(box).Width * 2;

        view.PlaybackVisual = _ => new ElementVisual(1, 0, 0, 1) { OwnShiftX = 2 };
        Assert.Null(view.ShownElementAt(home));
        Assert.Equal("box", view.ShownElementAt(home + new Point(shift, 0))?.Id);

        view.PlaybackVisual = _ => ElementVisual.Absent;
        Assert.Null(view.ShownElementAt(home));
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void Dragging_the_end_of_a_curve_keeps_its_shape()
    {
        var paths = new MotionPaths();
        var overlay = new MotionPathOverlay(paths);
        var (_, slide, box) = Deck();
        slide.AddAnimation(new AnimationEffect { Id = "c", TargetId = box.Id, Category = AnimationCategory.MotionPath, Preset = "curve" });
        var drawn = Assert.Single(overlay.Paths(slide, box, new Rect(100, 100, 50, 40), new Rect(0, 0, 1000, 600)));
        var grip = overlay.GripAt([drawn], drawn.Points[^1]);
        Assert.True(grip!.IsEnd);

        var end = drawn.Points[^1] + new Point(80, 30);
        var moved = overlay.Dragged(grip, end);

        Assert.Equal(drawn.Points.Count, moved.Points.Count);
        Assert.Equal(drawn.Points[0], moved.Points[0]);
        Assert.True(Math.Abs(moved.Points[^1].X - end.X) < 0.01 && Math.Abs(moved.Points[^1].Y - end.Y) < 0.01);
        Assert.True(paths.Points(new AnimationEffect { Id = "x", TargetId = "t", Category = AnimationCategory.MotionPath, MotionPath = overlay.PathOf(moved) }).Count > 2);
    }

    [Fact]
    public void A_vertex_of_a_path_moves_alone_and_a_closed_path_resizes_instead_of_collapsing()
    {
        var paths = new MotionPaths();
        var overlay = new MotionPathOverlay(paths);
        var (_, slide, box) = Deck();
        slide.AddAnimation(new AnimationEffect { Id = "z", TargetId = box.Id, Category = AnimationCategory.MotionPath, Preset = "custom", MotionPath = "M 0 0 L 0.1 0.1 L 0.2 0 E" });
        var drawn = Assert.Single(overlay.Paths(slide, box, new Rect(100, 100, 50, 40), new Rect(0, 0, 1000, 600)));
        var middle = overlay.GripAt([drawn], drawn.Points[1]);
        Assert.Equal(1, middle!.Index);
        var moved = overlay.Dragged(middle, drawn.Points[1] + new Point(0, 20));
        Assert.Equal((drawn.Points[0], drawn.Points[2]), (moved.Points[0], moved.Points[2]));

        var square = paths.Points(new AnimationEffect { Id = "s", TargetId = "t", Category = AnimationCategory.MotionPath, Preset = "path-square" });
        var resized = paths.EndingAt(square, new MotionPoint(square[^1].X + 0.05, square[^1].Y + 0.05));
        Assert.True(resized.Max(point => point.X) - resized.Min(point => point.X) > square.Max(point => point.X) - square.Min(point => point.X));
    }

    [Fact]
    public void Reversing_a_path_runs_it_backwards()
    {
        var paths = new MotionPaths();
        var reversed = paths.Points(new AnimationEffect { Id = "r", TargetId = "t", Category = AnimationCategory.MotionPath, MotionPath = paths.Reversed(new AnimationEffect { Id = "l", TargetId = "t", Category = AnimationCategory.MotionPath, MotionPath = "M 0 0 L 0.2 0.1 E" }) });
        Assert.Equal(new[] { new MotionPoint(0.2, 0.1), new MotionPoint(0, 0) }, reversed);
    }
}
