using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round339OdtSymbolBulletTests
{
    [Fact]
    public void A_bullet_keeps_its_symbol_font_through_odt()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Styles.Page.Replace(new PageStyle(DefaultStyleNames.Standard));
        document.Styles.List.Replace(new ListStyle("Puntini", [.. Enumerable.Range(0, ListStyle.LevelCount).Select(_ => new ListLevel(NumberFormat.Bullet) { Bullet = "\uF0B7", BulletFont = "Symbol" })]));
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new TextParagraph("uno") { ListStyleName = "Puntini", Numbered = true, StyleName = DefaultStyleNames.Standard }.WithRuns([new TextRun("uno")])));

        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = new OdtReader().Read(stream).Value!;

        Assert.Equal("Symbol", read.Styles.List.Find("Puntini")!.Level(0).BulletFont);
    }
}
