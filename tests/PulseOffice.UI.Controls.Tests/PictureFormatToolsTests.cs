using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class PictureFormatToolsTests
{
    private sealed class FramedTarget(bool locked) : IFramedFormatTarget
    {
        public ObjectFrame Current { get; private set; } = new(0, 0, 4, 2, locked, null);

        public string Identity => "framed";

        public object State => Current;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) { }

        public ObjectFrame Frame => Current;

        public ObjectFrameLimits Limits => new("x", "y", 0, 100, 100);

        public void ChangeFrame(string field, ObjectFrame frame) => Current = frame;
    }

    private sealed class PictureTarget : IFormatTarget
    {
        public EmbeddedObject? Content { get; private set; } = new RasterImageObject { Id = "p", Data = new byte[] { 1 }, MediaType = "image/png" };

        public string Identity => "picture";

        public object State => Content!;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) => Content = change(Content!);
    }

    [Fact]
    public void A_crop_kept_rectangle_maps_back_to_the_fractions_it_came_from()
    {
        var crop = new PictureCrop(0.1, 0.2, 0.1, 0);
        var visible = new Rect(10, 10, 80, 40);
        var full = crop.Full(visible);

        Assert.Equal(100, full.Width, 6);
        Assert.Equal(50, full.Height, 6);
        Assert.Equal(crop, crop.Keeping(full, visible));
        Assert.Equal(new PictureCrop(0, 0, PictureCrop.Maximum, 0), crop.Keeping(full, new Rect(full.X - 5, full.Y, 1, full.Height)));
    }

    [Fact]
    public void Cropping_shrinks_the_frame_to_the_kept_part_instead_of_stretching_it()
    {
        var frame = new ObjectFrame(1, 2, 4, 2, true, null);
        var cropped = PictureCropFrame.Keeping(frame, new Rect(0, 0, 400, 200), new Rect(100, 0, 300, 200));

        Assert.Equal(2, cropped.X, 6);
        Assert.Equal(2, cropped.Y, 6);
        Assert.Equal(3, cropped.Width, 6);
        Assert.Equal(2, cropped.Height, 6);
    }

    [Fact]
    public void A_rotated_crop_moves_the_frame_along_the_rotated_axes()
    {
        var frame = new ObjectFrame(0, 0, 4, 4, true, 90);
        var cropped = PictureCropFrame.Keeping(frame, new Rect(0, 0, 400, 400), new Rect(200, 0, 200, 400));

        Assert.Equal(2, cropped.Width, 6);
        Assert.Equal(4, cropped.Height, 6);
        Assert.Equal(2, cropped.X + cropped.Width / 2, 6);
        Assert.Equal(3, cropped.Y + cropped.Height / 2, 6);
    }

    [Fact]
    public Task A_tiny_picture_gives_each_crop_handle_to_its_nearer_edge() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var kept = new Rect(100, 100, 12, 12);
        var overlay = new PictureCropOverlay(kept, kept, "crop");

        Assert.Equal(CropEdges.Right, overlay.EdgesAt(new Point(112, 106)));
        Assert.Equal(CropEdges.Left, overlay.EdgesAt(new Point(100, 106)));
        Assert.Equal(CropEdges.Right | CropEdges.Bottom, overlay.EdgesAt(new Point(113, 113)));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_rotated_overlay_hit_tests_in_the_picture_frame() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var kept = new Rect(0, 0, 100, 50);
        var overlay = new PictureCropOverlay(kept, kept, "crop", 90);

        Assert.Equal(CropEdges.Right, overlay.EdgesAt(overlay.Local(new Point(50, 75))));
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_overlay_keeps_the_crop_inside_the_full_picture() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var kept = new Rect(10, 10, 80, 30);
        var overlay = new PictureCropOverlay(new Rect(0, 0, 100, 50), kept, "crop");

        overlay.Drag(CropEdges.Left | CropEdges.Top, kept, new Vector(-30, -30));
        Assert.Equal(new Rect(0, 0, 90, 40), overlay.Kept);
        overlay.Drag(CropEdges.Right, kept, new Vector(-200, 0));
        Assert.Equal(2, overlay.Kept.Width, 6);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task With_the_aspect_locked_changing_the_width_shows_the_new_height_at_once() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new FramedTarget(locked: true);
        var section = new ObjectFormatSections(new TextCatalog(UiLanguage.English)).Sections(target).Single(item => item.Key == "size").Build();
        new Window { Content = section }.Show();
        Dispatcher.UIThread.RunJobs();
        var boxes = section.GetLogicalDescendants().OfType<NumberBox>().ToList();
        var width = boxes[0];
        var entry = width.GetLogicalDescendants().OfType<TextBox>().First();

        entry.Text = "8";
        width.Read();

        Assert.Equal(4, target.Current.Height, 6);
        Assert.Equal(4, boxes[1].Value, 6);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Name_and_alt_text_stay_editable_under_protection_and_geometry_does_not()
    {
        var sections = new ObjectFormatSections(new TextCatalog(UiLanguage.English)).Sections(new FramedTarget(false)).ToList();

        Assert.False(Assert.Single(sections).OpenUnderProtection);
    }

    [Fact]
    public Task Replace_colours_starts_with_one_row_and_adds_another_on_request() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new PictureTarget();
        var pixels = new BitmapPixels();
        var services = new PictureFormatServices(new TextCatalog(UiLanguage.English), pixels, new RasterRecolor(pixels), new ColorCorrectionPresets(), null!);
        var section = new ReplaceColoursSection(target, services, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact));

        Assert.Equal(1, section.RowCount);
        Assert.Empty(section.Rules);
        section.PickColour(0xFF0000);
        section.Add();

        Assert.Equal(2, section.RowCount);
        Assert.Equal(0xFF0000u, Assert.Single(section.Rules).Source);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_rebuilt_replace_colours_section_keeps_the_picked_colour() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var target = new PictureTarget();
        var pixels = new BitmapPixels();
        var sections = new PictureFormatSections(new PictureFormatServices(new TextCatalog(UiLanguage.English), pixels, new RasterRecolor(pixels), new ColorCorrectionPresets(), null!));
        var replace = sections.Sections(target).Single(section => section.Key == "replaceColours");

        ((ReplaceColoursSection)replace.Build()).PickColour(0xFF0000);
        var rebuilt = (ReplaceColoursSection)replace.Build();

        Assert.Equal(["#FF0000"], rebuilt.Sources);
        return Task.CompletedTask;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void A_picture_gets_the_picture_crop_and_replace_colour_sections()
    {
        var pixels = new BitmapPixels();
        var sections = new PictureFormatSections(new PictureFormatServices(new TextCatalog(UiLanguage.English), pixels, new RasterRecolor(pixels), new ColorCorrectionPresets(), null!));

        Assert.Equal(["picture", "crop", "replaceColours"], sections.Sections(new PictureTarget()).Select(section => section.Key));
        Assert.Empty(sections.Sections(new FramedTarget(false)));
    }
}
