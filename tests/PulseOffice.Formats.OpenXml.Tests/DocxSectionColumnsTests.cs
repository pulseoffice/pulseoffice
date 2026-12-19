using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DocxSectionColumnsTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private TextDocument Read(TextDocument document)
    {
        using var stream = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        return _composer.Reader(DocxFlavour.Document).Read(stream).Value!;
    }

    private static ParagraphBlock Paragraph(TextDocument document, string text) => new(document.NextId("p"), text, DefaultStyleNames.Standard);

    private static SectionBlock Section(TextDocument document, int count, params string[] texts) =>
        new(document.NextId("s"), "S" + count, new BlockContainer([.. texts.Select(text => Paragraph(document, text))])) { Columns = new SectionColumns(count, Twip.FromCentimeters(0.5)) };

    private static TextDocument New()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Styles.Page.Replace(new PageStyle(DefaultStyleNames.Standard));
        return document;
    }

    public static TheoryData<string> Layouts => ["p 3 p 2 p", "p 3 2 p", "p 3 p 2", "p 2"];

    [Theory]
    [MemberData(nameof(Layouts))]
    public void Every_section_keeps_its_column_count(string layout)
    {
        var document = New();
        var index = 0;
        foreach (var token in layout.Split(' '))
            document.Body.Add(token == "p" ? Paragraph(document, "t" + index++) : Section(document, int.Parse(token, System.Globalization.CultureInfo.InvariantCulture), "a" + index++, "b" + index++));

        var read = Read(document);

        Assert.Equal(
            document.Body.Blocks.Select(block => block is SectionBlock section ? section.Columns.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : ((ParagraphBlock)block).Text),
            read.Body.Blocks.Select(block => block is SectionBlock section ? section.Columns.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : ((ParagraphBlock)block).Text));
    }

    [Fact]
    public void A_page_style_break_inside_a_column_region_starts_a_new_page_with_that_style_and_the_same_columns()
    {
        var document = New();
        var landscape = new PageStyle("Wide") { Orientation = PageOrientation.Landscape };
        document.Styles.Page.Replace(landscape);
        var section = Section(document, 2, "a", "b");
        var broken = (ParagraphBlock)section.Content.Blocks[1];
        broken.Content = broken.Content with { PageStyleName = "Wide" };
        document.Body.Add(Paragraph(document, "t"));
        document.Body.Add(section);
        document.Body.Add(Paragraph(document, "u"));

        var read = Read(document);

        var region = Assert.Single(read.Body.Blocks.OfType<SectionBlock>(), inner => inner.Columns.Count == 2);
        Assert.Equal(["a", "b"], region.Content.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text));
        var b = (ParagraphBlock)region.Content.Blocks[1];
        Assert.Equal(PageOrientation.Landscape, read.Styles.Page.Find(b.Content.PageStyleName)!.Orientation);
    }
}
