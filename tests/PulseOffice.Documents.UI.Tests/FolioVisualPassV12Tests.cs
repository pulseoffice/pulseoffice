using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioVisualPassV12Tests
{
    [Fact]
    public Task A_field_beside_a_tall_image_is_shaded_as_tall_as_its_text() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(focus: false);
        var content = new LayoutRect(72, 72, 400, 600);
        var field = new GlyphRun(GlyphRunKind.Text, new FontKey("Liberation Serif", 12, false, false), "7", 0, 0, 0, [6])
        {
            Style = new TextRun("7") { Field = TextFieldKind.PageNumber },
        };
        var line = new LineBox(new ComposedLine("a", 0, 0, 1, 100, 300, 290, 10, [field]), 72, 100);
        var body = new PageContent { Lines = [line], Columns = [new AreaBox(AreaKind.Column, content, [])], Body = content };
        var page = new PageBox(0, "Standard", 600, 800, content, body, new PageStart(0, 0, "Standard"), PageStories.None);
        var recorder = new FillRecorder();

        scene.Services.GetRequiredService<IPageRenderer>().Paint(recorder, page, _ => null, new PageMarks(true));

        var shade = Assert.Single(recorder.Fills, fill => Math.Abs(fill.X - 72) < 0.01 && Math.Abs(fill.Width - 6) < 0.01);
        Assert.InRange(shade.Height, 12, 20);
        Assert.InRange(390 - shade.Y, 10, 14);
    }, CancellationToken.None);

    [Fact]
    public void A_book_spread_wider_than_the_view_opens_on_the_page_that_exists()
    {
        var desk = new PageDesk();
        var arrangement = desk.Arrange([(600, 800), (600, 800), (600, 800)], 1, 660, DeskLayout.Book);
        var follower = new BookSpreadFollower(new Avalonia.Controls.ScrollViewer());

        var offset = follower.Offset(arrangement, new Rect(0, 0, 660, 500))!.Value;
        var first = arrangement.Pages[0];

        Assert.InRange(first.X - offset, 0, 60);
        Assert.Null(follower.Offset(arrangement, new Rect(offset, 0, 660, 500)));
    }

    private sealed class FillRecorder : IPageSurface
    {
        public List<LayoutRect> Fills { get; } = [];

        public void Fill(LayoutRect rect, uint argb) => Fills.Add(rect);

        public void BeginObject(LayoutRect bounds, double rotationDegrees)
        {
        }

        public void EndObject()
        {
        }

        public void Line(double x1, double y1, double x2, double y2, uint argb, double thickness, PageStroke stroke = PageStroke.Solid)
        {
        }

        public void Frame(LayoutRect rect, uint argb, double thickness, PageStroke stroke = PageStroke.Solid)
        {
        }

        public void Glyphs(GlyphRun run, double x, double baseline, uint argb)
        {
        }

        public void RotatedGlyphs(GlyphRun run, double x, double baseline, uint argb, double degrees)
        {
        }

        public void Embedded(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform)
        {
        }
    }
}
