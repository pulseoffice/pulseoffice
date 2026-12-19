using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DocxPageGridAndSectionIndentTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void Grid_pitch_and_section_indents_cross_and_the_rest_is_declared()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var page = document.Styles.Page.All[0];
        page.FootnoteMaximumHeight = Twip.FromCentimeters(3);
        page.TextGrid = new PageTextGrid { Mode = TextGridMode.Lines, BaseHeight = 15, RubyHeight = 3 };
        document.Body.Replace([
            new ParagraphBlock("a", new TextParagraph("a") { Runs = [new TextRun("a")] }),
            new SectionBlock("s1", "Section1", new BlockContainer([new ParagraphBlock("p", new TextParagraph("x") { Runs = [new TextRun("x")] })])) { IndentLeft = Twip.FromPoints(18) },
            new ParagraphBlock("z", new TextParagraph("z") { Runs = [new TextRun("z")] }),
        ]);
        var writer = _composer.Writer(DocxFlavour.Document);

        var losses = writer.CheckFidelity(document).Losses.Select(loss => loss.Code).ToList();
        using var stream = new MemoryStream();
        Assert.True(writer.Write(document, stream).Succeeded);
        stream.Position = 0;
        var back = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        Assert.Contains("DOCX277", losses);
        Assert.Contains("DOCX278", losses);
        Assert.Contains("DOCX279", losses);
        var grid = back.Styles.Page.All.Select(style => style.TextGrid).First(found => found is not null)!;
        Assert.Equal(TextGridMode.Lines, grid.Mode);
        Assert.Equal(18, grid.Pitch, 3);
        Assert.Equal(Twip.FromPoints(18), back.Body.Blocks.OfType<SectionBlock>().Single().IndentLeft);
    }

    [Fact]
    public void Section_background_crosses_odt_and_docx_and_is_declared_for_word()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new SectionBlock("s1", "Section1", new BlockContainer([new ParagraphBlock("p", new TextParagraph("x") { Runs = [new TextRun("x")] })])) { Background = 0xFFFFEEAA }]);
        var writer = _composer.Writer(DocxFlavour.Document);
        using var docx = new MemoryStream();
        using var odt = new MemoryStream();
        Assert.True(writer.Write(document, docx).Succeeded);
        Assert.True(new PulseOffice.Formats.Odf.Odt.OdtWriter().Write(document, odt).Succeeded);
        docx.Position = 0;
        odt.Position = 0;

        Assert.Contains("DOCX280", writer.CheckFidelity(document).Losses.Select(loss => loss.Code));
        foreach (var back in new[] { _composer.Reader(DocxFlavour.Document).Read(docx).Value!, new PulseOffice.Formats.Odf.Odt.OdtReader().Read(odt).Value! })
            Assert.Equal(0xFFFFEEAAu, back.Body.Blocks.OfType<SectionBlock>().Single().Background);
    }

    [Fact]
    public void Table_text_flow_crosses_odt_and_docx_and_is_declared_for_word()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([new ParagraphBlock("c", "x")]))])], [Twip.FromPoints(100)]) { KeepWithNext = true, AllowSplit = false },
            new ParagraphBlock("p", "after")]);
        var writer = _composer.Writer(DocxFlavour.Document);
        using var docx = new MemoryStream();
        using var odt = new MemoryStream();
        Assert.True(writer.Write(document, docx).Succeeded);
        Assert.True(new PulseOffice.Formats.Odf.Odt.OdtWriter().Write(document, odt).Succeeded);
        docx.Position = 0;
        odt.Position = 0;

        Assert.Contains("DOCX281", writer.CheckFidelity(document).Losses.Select(loss => loss.Code));
        foreach (var back in new[] { _composer.Reader(DocxFlavour.Document).Read(docx).Value!, new PulseOffice.Formats.Odf.Odt.OdtReader().Read(odt).Value! })
        {
            var table = back.Body.Blocks.OfType<TableBlock>().Single();
            Assert.True(table.KeepWithNext);
            Assert.False(table.AllowSplit);
        }
    }
}
