using System.IO.Compression;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round390UnpairedSurrogateTests
{
    private const string Cut = "\uDE00ß";
    private const string Replaced = "\uFFFDß";

    [Fact]
    public void Xlsx_escapes_a_lone_surrogate_as_excel_does_and_reads_it_back()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Workbook(), stream);

        Assert.Contains("_xDE00_ß", Entries(stream));
        stream.Position = 0;
        Assert.Equal(Cut, new XlsxReader().Read(stream).Value!.Sheets[0][CellAddress.First].Value.AsText());
    }

    [Fact]
    public void Ods_replaces_a_lone_surrogate_instead_of_dropping_it()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Workbook(), stream);

        Assert.Contains(Replaced, Entries(stream));
    }

    [Fact]
    public void Docx_and_odt_replace_a_lone_surrogate()
    {
        var document = new TextDocument();
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new TextParagraph(Cut)));

        using var docx = new MemoryStream();
        Assert.True(new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory()).Writer(DocxFlavour.Document).Write(document, docx).Succeeded);
        Assert.Contains(Replaced, Entries(docx));

        using var odt = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, odt).Succeeded);
        Assert.Contains(Replaced, Entries(odt));
    }

    [Fact]
    public void Pptx_and_odp_replace_a_lone_surrogate()
    {
        var themes = new ThemeCatalog();
        var master = new MasterFactory().CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new TextElement
        {
            Id = "t1",
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(8), Twip.FromCentimeters(2)),
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph(Cut)]),
        });
        deck.AddExisting(slide);

        using var pptx = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, pptx).Succeeded);
        Assert.Contains(Replaced, Entries(pptx));

        using var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, odp).Succeeded);
        Assert.Contains(Replaced, Entries(odp));
    }

    private static Workbook Workbook()
    {
        var workbook = new Workbook();
        workbook.AddSheet("S").SetValue(CellAddress.First, CellValue.Text(Cut));
        return workbook;
    }

    private static string Entries(MemoryStream stream)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var text = string.Concat(archive.Entries.Where(entry => entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
            .Select(entry => new StreamReader(entry.Open()).ReadToEnd()));
        stream.Position = 0;
        return text;
    }
}
