using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round344DeckModelTests
{
    private static ObjectElement Shape(string id, int z) => new()
    {
        Id = id,
        ZOrder = z,
        Bounds = new DocumentRect(new Twip(z * 100), new Twip(0), new Twip(100), new Twip(100)),
        Content = new ShapeObject { Id = id + "c", Shape = ShapeKind.Rectangle },
    };

    private static AnimationEffect Path(string? path, string preset = "line") => new()
    {
        Id = "p",
        TargetId = "a",
        Category = AnimationCategory.MotionPath,
        Preset = preset,
        Trigger = AnimationTrigger.OnClick,
        DurationMs = 1000,
        MotionPath = path,
    };

    [Fact]
    public void Placeholders_are_left_out_of_a_group()
    {
        var slide = new Slide("s", SlideLayout.TitleAndContent);
        var title = new TextElement { Id = "t", Text = new RichText(PlaceholderRole.Title, []) };
        slide.Add(title);
        slide.Add(Shape("a", 1));
        slide.Add(Shape("b", 2));

        var groups = new SlideGroupEditing().Group(slide, [title, slide.Find("a")!, slide.Find("b")!], null, "g");

        var group = Assert.Single(groups!);
        Assert.Equal(new[] { "a", "b" }, group.Members);
    }

    [Fact]
    public void Only_placeholders_and_one_shape_make_no_group()
    {
        var slide = new Slide("s", SlideLayout.TitleAndContent);
        var title = new TextElement { Id = "t", Text = new RichText(PlaceholderRole.Title, []) };
        slide.Add(title);
        slide.Add(Shape("a", 1));

        Assert.Null(new SlideGroupEditing().Group(slide, [title, slide.Find("a")!], null, "g"));
    }

    [Fact]
    public void Exit_and_path_tiles_rest_on_a_visible_centred_frame()
    {
        var preview = new AnimationPresetPreview();

        Assert.Equal(1, preview.Resting(AnimationCategory.Exit, "fly-out").Opacity, 3);
        Assert.Equal(PresetPreviewFrame.Rest, preview.Resting(AnimationCategory.MotionPath, "line"));
        Assert.Equal(1, preview.Resting(AnimationCategory.Entrance, "fade").Opacity, 3);
    }

    [Fact]
    public void Body_placeholders_shrink_text_on_overflow()
    {
        var frames = new TextFrameDefaults();

        Assert.Equal(TextAutofit.ShrinkText, frames.For(SlideLayout.TitleAndContent, PlaceholderRole.Body).Autofit);
        Assert.Equal(TextAutofit.None, frames.For(SlideLayout.TitleAndContent, PlaceholderRole.Title).Autofit);
    }

    [Fact]
    public void A_motion_path_is_read_sampled_and_written()
    {
        var paths = new MotionPaths();

        var end = paths.At(Path("M 0 0 L 0.5 0.25 E"), 1);
        var middle = paths.At(Path("M 0 0 L 0.5 0.25 E"), 0.5);

        Assert.Equal(new MotionPoint(0.5, 0.25), end);
        Assert.Equal(0.25, middle.X, 6);
        Assert.Equal("M 0 0 L 0.1 -0.2 E", paths.Line(new MotionPoint(0.1, -0.2)));
        Assert.Equal(new MotionPoint(0, 0.25), paths.Points(Path(null))[^1]);
    }

    [Fact]
    public void The_show_moves_an_element_along_its_path()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(Shape("a", 0));
        slide.AddAnimation(Path("M 0 0 L 0.5 0 E"));
        var scheduler = new AnimationScheduler();
        var schedule = scheduler.Schedule(slide);

        var after = scheduler.VisualAt("a", schedule, schedule.Max(item => item.EndMs) + 10);

        Assert.Equal(0.5, after.SlideShiftX, 3);
        Assert.False(after.IsIdentity);
    }
}
