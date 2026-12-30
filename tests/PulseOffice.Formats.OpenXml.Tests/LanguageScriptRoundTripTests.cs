using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class LanguageScriptRoundTripTests
{
    private static readonly DocxComposer Docx = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    public static TheoryData<string> Tags => ["sr-Latn-RS", "uz-Cyrl-UZ", "zh-Hant", "zh-Hant-TW", "es-419", "ca-ES-valencia", "de"];

    [Theory]
    [MemberData(nameof(Tags))]
    public void Text_keeps_its_language(string tag)
    {
        var odt = new MemoryStream();
        Assert.True(new OdtWriter().Write(Text(tag), odt).Succeeded);
        var docx = new MemoryStream();
        Assert.True(Docx.Writer(DocxFlavour.Document).Write(Text(tag), docx).Succeeded);
        odt.Position = docx.Position = 0;

        Assert.Equal(tag, LanguageOf(new OdtReader().Read(odt).Value!));
        Assert.Equal(tag, LanguageOf(Docx.Reader(DocxFlavour.Document).Read(docx).Value!));
    }

    [Theory]
    [MemberData(nameof(Tags))]
    public void Slides_keep_their_language(string tag)
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var languages = tag.StartsWith("zh", StringComparison.Ordinal) ? new TextLanguages("sr-Latn-RS", tag) : new TextLanguages(tag, "zh-Hant-HK");
        var deck = new Presentation { Theme = themes.Find("Slate")!, Master = masters.CreateStandard(themes.Find("Slate")!), DefaultLanguages = languages };
        var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, odp).Succeeded);
        var pptx = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, pptx).Succeeded);
        odp.Position = pptx.Position = 0;

        Assert.Equal((languages.Western, languages.Asian), Defaults(new OdpReader(themes, masters).Read(odp).Value!));
        Assert.Equal((languages.Western, languages.Asian), Defaults(new PptxReader(themes, masters).Read(pptx).Value!));
    }

    [Theory]
    [MemberData(nameof(Tags))]
    public void Cells_keep_their_language(string tag)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(CellAddress.First, CellValue.Text("x"));
        sheet.SetStyle(CellAddress.First, workbook.Styles.Intern(CellStyle.Default with { Language = tag }));
        var ods = new MemoryStream();
        new OdsWriter().Write(workbook, ods);
        ods.Position = 0;
        var read = new OdsReader().Read(ods).Value!;

        Assert.Equal(tag, read.Styles.Get(read.Sheets[0][CellAddress.First].StyleId).Language);
    }

    private static (string?, string?) Defaults(Presentation deck) => (deck.DefaultLanguages.Western, deck.DefaultLanguages.Asian);

    private static TextDocument Text(string tag)
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock("p1", new TextParagraph("tekst").WithRuns([new TextRun("tekst") { Language = tag }]))]);
        return document;
    }

    private static string? LanguageOf(TextDocument document) =>
        document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(block => block.Content.Runs).First(run => run.Text.Length > 0).Language;
}
