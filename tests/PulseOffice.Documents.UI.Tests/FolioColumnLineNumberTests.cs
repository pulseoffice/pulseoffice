using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Rendering;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioColumnLineNumberTests
{
    [Fact]
    public Task Each_column_gets_its_numbers_beside_it_at_one_fixed_size() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(focus: false);
        var content = new LayoutRect(72, 72, 400, 600);
        var left = new LineBox(Line("a", 24), 72, 100);
        var right = new LineBox(Line("b", 11), 282, 100);
        var body = new PageContent
        {
            Lines = [left, right],
            Columns = [new AreaBox(AreaKind.Column, new LayoutRect(72, 72, 190, 600), []), new AreaBox(AreaKind.Column, new LayoutRect(282, 72, 190, 600), [])],
            Body = content,
        };
        var page = new PageBox(0, "Standard", 600, 800, content, body, new PageStart(0, 0, "Standard"), PageStories.None);
        var numbering = new PulseOffice.Documents.Styles.LineNumbering(1) { Distance = 10 };
        var recorder = new GlyphRecorder();

        scene.Services.GetRequiredService<IPageRenderer>().Paint(recorder, page, _ => null, new PageMarks(false) { Numbering = numbering, LineNumber = _ => 5 });

        Assert.Equal(2, recorder.Numbers.Count);
        Assert.True(recorder.Numbers[0].X < 72 - 10 + 0.01);
        Assert.True(recorder.Numbers[1].X < 282 - 10 + 0.01 && recorder.Numbers[1].X > 262);
        Assert.Equal(recorder.Numbers[0].Size, recorder.Numbers[1].Size);
    }, CancellationToken.None);

    private static ComposedLine Line(string paragraph, double size) =>
        new(paragraph, 0, 0, 1, 100, size * 1.2, size, size * 0.2,
            [new GlyphRun(GlyphRunKind.Text, new PulseOffice.Documents.Layout.Measurement.FontKey("Liberation Serif", size, false, false), "x", 0, 0, 0, [size * 0.5])]);

    private sealed class GlyphRecorder : IPageSurface
    {
        public List<(double X, double Size)> Numbers { get; } = [];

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

        public void Glyphs(GlyphRun run, double x, double baseline, uint argb)
        {
            if (run.Text == "5") Numbers.Add((x, run.Font.Size));
        }

        public void RotatedGlyphs(GlyphRun run, double x, double baseline, uint argb, double degrees)
        {
        }

        public void Embedded(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform)
        {
        }
    }
}
