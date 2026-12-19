using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Rendering;
using LayoutRect = PulseOffice.Documents.Layout.Tree.LayoutRect;
using TextParagraph = PulseOffice.Text.Rich.TextParagraph;
using TextRun = PulseOffice.Text.Rich.TextRun;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioOutlineTextPaintTests
{
    [Fact]
    public Task Outline_text_is_painted_hollow_with_an_ink_ring_and_a_paper_fill() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Document.Body.Add(new ParagraphBlock(scene.Document.NextId("p"),
            new TextParagraph("Hollow") { Runs = [new TextRun("Hollow") { Outline = true }] }));
        var page = scene.Services.GetRequiredService<IDocumentLayoutEngine>().Layout(scene.Document).Pages[0];
        var surface = new ColourRecorder();

        scene.Services.GetRequiredService<IPageRenderer>().Paint(surface, page);

        var colours = surface.Painted.Where(entry => entry.Text == "Hollow").Select(entry => entry.Argb).ToList();
        Assert.Equal(9, colours.Count);
        Assert.Equal(0xFFFFFFFFu, colours[^1]);
        Assert.All(colours.Take(8), colour => Assert.NotEqual(0xFFFFFFFFu, colour));
    }, CancellationToken.None);

    [Fact]
    public Task Outline_text_on_a_coloured_page_is_filled_with_the_page_colour() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        foreach (var style in scene.Document.Styles.Page.All) style.Background = 0xFFEEDDCC;
        scene.Document.Body.Add(new ParagraphBlock(scene.Document.NextId("p"),
            new TextParagraph("Hollow") { Runs = [new TextRun("Hollow") { Outline = true }] }));
        var page = scene.Services.GetRequiredService<IDocumentLayoutEngine>().Layout(scene.Document).Pages[0];
        var surface = new ColourRecorder();

        scene.Services.GetRequiredService<IPageRenderer>().Paint(surface, page);

        Assert.Equal(0xFFEEDDCCu, surface.Painted.Last(entry => entry.Text == "Hollow").Argb);
    }, CancellationToken.None);

    private sealed class ColourRecorder : IPageSurface
    {
        public List<(string Text, uint Argb)> Painted { get; } = [];

        public void BeginObject(LayoutRect bounds, double rotationDegrees)
        {
        }

        public void EndObject()
        {
        }

        public void Fill(LayoutRect rect, uint argb)
        {
        }

        public void Line(double x1, double y1, double x2, double y2, uint argb, double thickness, PageStroke stroke = PageStroke.Solid)
        {
        }

        public void Frame(LayoutRect rect, uint argb, double thickness, PageStroke stroke = PageStroke.Solid)
        {
        }

        public void Glyphs(PulseOffice.Documents.Layout.Tree.GlyphRun run, double x, double baseline, uint argb) => Painted.Add((run.Text, argb));

        public void RotatedGlyphs(PulseOffice.Documents.Layout.Tree.GlyphRun run, double x, double baseline, uint argb, double degrees)
        {
        }

        public void Embedded(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform)
        {
        }
    }
}
