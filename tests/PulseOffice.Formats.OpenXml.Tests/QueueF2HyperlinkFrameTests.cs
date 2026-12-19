using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class QueueF2HyperlinkFrameTests
{
    [Fact]
    public void Hyperlink_target_frame_crosses_docx_and_odt()
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        TextRun[] runs = [new("site") { Hyperlink = "https://example.org/", HyperlinkFrame = "_blank" }];
        document.Body.Replace([new ParagraphBlock("p", new TextParagraph("site") { Runs = runs })]);
        using var docx = new MemoryStream();
        using var odt = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, docx).Succeeded);
        Assert.True(new OdtWriter().Write(document, odt).Succeeded);
        docx.Position = 0;
        odt.Position = 0;

        foreach (var read in new[] { composer.Reader(DocxFlavour.Document).Read(docx).Value!, new OdtReader().Read(odt).Value! })
            Assert.Equal("_blank", Assert.IsType<ParagraphBlock>(read.Body[0]).Content.Runs.Single().HyperlinkFrame);
    }

    [Fact]
    public void Link_styles_cross_docx_as_words_built_in_hyperlink_styles()
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Replace([new ParagraphBlock("p", new TextParagraph("x") { Runs = [new TextRun("x") { StyleName = DefaultStyleNames.VisitedInternetLink }] })]);
        using var docx = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, docx).Succeeded);
        docx.Position = 0;
        using (var package = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(docx, false))
        {
            var styles = package.MainDocumentPart!.StyleDefinitionsPart!.Styles!.Elements<DocumentFormat.OpenXml.Wordprocessing.Style>().ToList();
            Assert.Contains(styles, style => style.StyleId?.Value == "Hyperlink" && style.StyleName?.Val?.Value == "Hyperlink");
            Assert.Contains(styles, style => style.StyleId?.Value == "FollowedHyperlink" && style.StyleName?.Val?.Value == "FollowedHyperlink");
        }
        docx.Position = 0;

        var back = composer.Reader(DocxFlavour.Document).Read(docx).Value!;
        Assert.NotNull(back.Styles.Character.Find(DefaultStyleNames.InternetLink));
        Assert.Equal(DefaultStyleNames.VisitedInternetLink, Assert.IsType<ParagraphBlock>(back.Body[0]).Content.Runs.Single().StyleName);
    }
}
