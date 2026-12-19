using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class CharacterBorderRotationTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static TextDocument Sample(int rotation)
    {
        var document = new TextDocument();
        document.Body.Replace([new ParagraphBlock("p1", new TextParagraph("ab").WithRuns(
        [
            new TextRun("a") { Border = new CharacterBorder(new BorderLine(1, 0xFFFF0000) { Style = BorderLineStyle.Dashed }, 2) },
            new TextRun("b") { Rotation = rotation },
        ]))]);
        return document;
    }

    private static IReadOnlyList<TextRun> Runs(TextDocument document) => document.Body.Blocks.OfType<ParagraphBlock>().First().Content.Runs;

    private static TextDocument Through(TextDocument document, ITextDocumentWriter writer, ITextDocumentReader reader)
    {
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        return reader.Read(stream).Value!;
    }

    [Fact]
    public void OdtKeepsBorderAndAngle()
    {
        var runs = Runs(Through(Sample(270), new OdtWriter(), new OdtReader()));

        Assert.Equal((BorderLineStyle.Dashed, 0xFFFF0000u, 2.0), (runs[0].Border!.Line!.Style, runs[0].Border!.Line!.Color, runs[0].Border!.Padding));
        Assert.Equal(270, runs[1].Rotation);
    }

    [Fact]
    public void DocxKeepsBorderAndQuarterTurn()
    {
        var runs = Runs(Through(Sample(90), _composer.Writer(DocxFlavour.Document), _composer.Reader(DocxFlavour.Document)));

        Assert.Equal((BorderLineStyle.Dashed, 2.0), (runs[0].Border!.Line!.Style, runs[0].Border!.Padding));
        Assert.Equal(90, runs[1].Rotation);
    }

    [Fact]
    public void DocxDeclaresTheReverseTurn() =>
        Assert.Contains(_composer.Writer(DocxFlavour.Document).CheckFidelity(Sample(270)).Losses, loss => loss.Code == "DOCX275");
}
