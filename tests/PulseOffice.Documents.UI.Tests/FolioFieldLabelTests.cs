using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using Xunit;
using GlyphRun = PulseOffice.Documents.Layout.Tree.GlyphRun;
using LayoutRect = PulseOffice.Documents.Layout.Tree.LayoutRect;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFieldLabelTests
{
    [Theory]
    [InlineData(TextDirection.RightToLeft)]
    [InlineData(null)]
    public Task A_field_split_by_its_direction_levels_gets_one_label_at_its_start(TextDirection? direction) => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var date = new TextRun("24 ديسمبر 2026") { Field = TextFieldKind.Date };
        scene.Document.Body.Add(new ParagraphBlock(scene.Document.NextId("p"), new TextParagraph("a " + date.Text) { Direction = direction, Runs = [new TextRun("a "), date] }));
        var page = scene.Services.GetRequiredService<IDocumentLayoutEngine>().Layout(scene.Document).Pages[0];
        var renderer = scene.Services.GetRequiredService<IPageRenderer>();
        var surface = new LabelRecorder();
        renderer.Paint(surface, page, marks: new PageMarks(false) { FieldName = run => run.Field.ToString(), LabelsRightToLeft = direction is not null });

        var (label, left) = Assert.Single(surface.Labels);
        Assert.Equal(("Date", direction is not null), (label.Text, label.RightToLeft));
        var pieces = surface.Pieces.Where(piece => piece.Run.Style?.Field == TextFieldKind.Date).ToList();
        Assert.True(pieces.Count > 1);
        if (direction is null) Assert.Equal(pieces.Min(piece => piece.X) + 1.5, left, 3);
        else Assert.Equal(pieces.Max(piece => piece.X + piece.Run.Width) - LabelRecorder.Width - 1.5, left, 3);
    }, CancellationToken.None);

    private sealed class LabelRecorder : IPageSurface
    {
        public const double Width = 20;

        public List<(PageLabel Label, double Left)> Labels { get; } = [];

        public List<(GlyphRun Run, double X)> Pieces { get; } = [];

        public double LabelWidth(PageLabel label) => Width;

        public void Label(PageLabel label, double left, double baseline, uint argb) => Labels.Add((label, left));

        public void Glyphs(GlyphRun run, double x, double baseline, uint argb) => Pieces.Add((run, x));

        public void RotatedGlyphs(GlyphRun run, double x, double baseline, uint argb, double degrees)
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

        public void Embedded(PulseOffice.Document.Embedding.EmbeddedObject content, LayoutRect bounds, ObjectTransform transform)
        {
        }
    }
}
