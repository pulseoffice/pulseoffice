using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round339DocxSymbolBulletTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_bullet_keeps_its_symbol_font_through_docx()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Styles.Page.Replace(new PageStyle(DefaultStyleNames.Standard));
        document.Styles.List.Replace(new ListStyle("Puntini", [.. Enumerable.Range(0, ListStyle.LevelCount).Select(_ => new ListLevel(NumberFormat.Bullet) { Bullet = "\uF0B7", BulletFont = "Symbol" })]));
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new TextParagraph("uno") { ListStyleName = "Puntini", Numbered = true, StyleName = DefaultStyleNames.Standard }.WithRuns([new TextRun("uno")])));

        using var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = _composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        var level = read.Styles.List.Find("Puntini")!.Level(0);
        Assert.Equal("\uF0B7", level.Bullet);
        Assert.Equal("Symbol", level.BulletFont);
    }
}
