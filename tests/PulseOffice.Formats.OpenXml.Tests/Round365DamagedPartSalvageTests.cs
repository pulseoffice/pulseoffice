using System.IO.Compression;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round365DamagedPartSalvageTests
{
    private readonly DocxComposer _composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_bad_character_in_the_document_part_keeps_the_text_before_it()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Body.Add(new ParagraphBlock("p1", "primo"));
        document.Body.Add(new ParagraphBlock("p2", "secondo"));
        using var buffer = new MemoryStream();
        Assert.True(_composer.Writer(DocxFlavour.Document).Write(document, buffer).Succeeded);

        using var damaged = Damage(buffer, "word/document.xml", xml => xml.Replace(">secondo<", ">secondo<<", StringComparison.Ordinal));
        var result = _composer.Reader(DocxFlavour.Document).Read(damaged);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Contains(result.Value!.Body.Blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Text == "primo");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "DOCX105");
    }

    [Fact]
    public void A_bad_character_in_a_slide_keeps_the_slide_and_its_shapes_before_it()
    {
        var theme = new ThemeCatalog().Default;
        var master = new MasterFactory().CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement { Id = "forma", Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(3000), new Twip(2000)), Content = new ShapeObject { Id = "forma", Shape = ShapeKind.Rectangle } });
        deck.AddExisting(slide);
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);

        using var damaged = Damage(buffer, "ppt/slides/slide1.xml", xml => xml.Replace("</p:spTree>", "<</p:spTree>", StringComparison.Ordinal));
        var result = new PptxReader(new ThemeCatalog(), new MasterFactory()).Read(damaged);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        Assert.Single(result.Value!.Slides);
        Assert.NotEmpty(result.Value.Slides[0].Elements);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == "PPTX026");
    }

    private static MemoryStream Damage(MemoryStream source, string part, Func<string, string> change)
    {
        source.Position = 0;
        var output = new MemoryStream();
        using (var input = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in input.Entries)
            {
                using var reader = new StreamReader(entry.Open());
                var text = reader.ReadToEnd();
                using var writer = new StreamWriter(target.CreateEntry(entry.FullName).Open());
                writer.Write(entry.FullName == part ? change(text) : text);
            }
        }

        output.Position = 0;
        return output;
    }
}
