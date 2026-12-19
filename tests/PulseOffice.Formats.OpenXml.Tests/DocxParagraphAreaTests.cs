using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DocxParagraphAreaTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument RoundTrip(TextDocument document, out IReadOnlyList<string> losses)
    {
        var writer = _composer.Writer(DocxFlavour.Document);
        losses = [.. writer.CheckFidelity(document).Losses.Select(loss => loss.Code)];
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }

    private TextDocument With(ShapeFill fill)
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new ParagraphBlock("p", new TextParagraph("a") { Runs = [new TextRun("a")], Fill = fill })]);
        return document;
    }

    [Fact]
    public void A_stripe_hatch_becomes_a_shading_pattern_and_comes_back()
    {
        var hatch = new ShapeFill { Kind = ShapeFillKind.Hatch, Hatch = new ShapeHatch { Kind = HatchKind.Single, AngleDegrees = 90, ColorHex = "#112233", BackgroundHex = "#FFEEDD" } };

        var back = RoundTrip(With(hatch), out var losses);

        Assert.DoesNotContain("DOCX276", losses);
        var fill = Assert.IsType<ParagraphBlock>(back.Body[0]).Content.Fill!;
        Assert.Equal(ShapeFillKind.Hatch, fill.Kind);
        Assert.Equal(90, fill.Hatch.AngleDegrees);
        Assert.Equal("#FFEEDD", fill.Hatch.BackgroundHex);
    }

    [Fact]
    public void A_gradient_is_declared_and_written_as_its_first_colour()
    {
        var gradient = new ShapeFill { Kind = ShapeFillKind.Gradient, Gradient = new ShapeGradient { Stops = [new("#FF0000", 0), new("#0000FF", 1)] } };

        var back = RoundTrip(With(gradient), out var losses);

        Assert.Contains("DOCX276", losses);
        Assert.Equal(0xFFFF0000u, Assert.IsType<ParagraphBlock>(back.Body[0]).Content.Fill!.SolidArgb);
    }
}
