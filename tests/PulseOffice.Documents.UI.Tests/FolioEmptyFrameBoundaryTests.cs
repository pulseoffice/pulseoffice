using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Foundation.Units;
using LayoutRect = PulseOffice.Documents.Layout.Tree.LayoutRect;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioEmptyFrameBoundaryTests
{
    [Fact]
    public Task An_empty_text_frame_shows_its_boundary_while_text_boundaries_are_on() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        Assert.True(scene.Services.GetRequiredService<IFolioObjectEditing>().InsertTextFrame(scene.Editor, new DocumentSize(Twip.FromPoints(120), Twip.FromPoints(60))));
        var page = scene.Editor.Layout.Pages[0];
        var frame = page.Objects.Single().Bounds;
        var renderer = scene.Services.GetRequiredService<IPageRenderer>();

        var shown = new FrameRecorder();
        renderer.Paint(shown, page, _ => null, new PageMarks(false) { Boundaries = true });
        var hidden = new FrameRecorder();
        renderer.Paint(hidden, page, _ => null, new PageMarks(false));

        Assert.Equal(hidden.Frames.Count(drawn => drawn == frame) + 1, shown.Frames.Count(drawn => drawn == frame));
    }, CancellationToken.None);

    private sealed class FrameRecorder : IPageSurface
    {
        public List<LayoutRect> Frames { get; } = [];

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

        public void Frame(LayoutRect rect, uint argb, double thickness, PageStroke stroke = PageStroke.Solid) => Frames.Add(rect);

        public void Glyphs(PulseOffice.Documents.Layout.Tree.GlyphRun run, double x, double baseline, uint argb)
        {
        }

        public void RotatedGlyphs(PulseOffice.Documents.Layout.Tree.GlyphRun run, double x, double baseline, uint argb, double degrees)
        {
        }

        public void Embedded(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform)
        {
        }
    }
}
