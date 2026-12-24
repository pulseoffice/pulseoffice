using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round405PptxTableAndEmbeddedObjectTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(EmbeddedObject content)
    {
        var theme = _themes.Find("Light")!;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        slide.Add(new ObjectElement { Id = content.Id, Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(6000), new Twip(3000)), Content = content });
        return deck;
    }

    private MemoryStream Written(Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    private Presentation Read(MemoryStream buffer)
    {
        buffer.Position = 0;
        return new PptxReader(_themes, _masters).Read(buffer).Value!;
    }

    [Fact]
    public void Table_text_size_is_written_on_every_run_and_an_absent_size_reads_as_the_presentation_default()
    {
        var table = new DataTableObject
        {
            Id = "t1",
            Query = new DataQuerySource { ConnectionId = "", Sql = "" },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("Head", DataValueKind.Text)], Rows = [["1"]] },
        };
        using var buffer = Written(Deck(table));
        using (var package = PresentationDocument.Open(buffer, true))
        {
            var runs = package.PresentationPart!.SlideParts.Single().Slide!.Descendants<D.Run>().ToList();
            Assert.Equal(2, runs.Count);
            Assert.All(runs, run => Assert.Equal(1100, run.RunProperties!.FontSize!.Value));
        }
        Assert.Equal(11, Read(buffer).Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<DataTableObject>().Single().Style.FontSize);

        using (var package = PresentationDocument.Open(buffer, true))
        {
            foreach (var properties in package.PresentationPart!.SlideParts.Single().Slide!.Descendants<D.RunProperties>()) properties.FontSize = null;
            package.PresentationPart.SlideParts.Single().Slide!.Save();
        }
        var back = Read(buffer).Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<DataTableObject>().Single();
        Assert.Equal(18, back.Style.FontSize);
        Assert.Empty(back.CellTexts);
    }

    [Fact]
    public void An_embedded_spreadsheet_is_an_ole_package_with_a_valid_prog_id_and_comes_back_as_the_same_file()
    {
        byte[] ods = [(byte)'P', (byte)'K', 3, 4, 9, 8, 7];
        var packaged = new PackagedObject { Id = "ole1", FileName = "Range.ods", MediaType = "application/vnd.oasis.opendocument.spreadsheet", Data = ods };
        using var buffer = Written(Deck(packaged));
        using (var package = PresentationDocument.Open(buffer, false))
        {
            var ole = package.PresentationPart!.SlideParts.Single().Slide!.Descendants<P.OleObject>().Single();
            Assert.Equal("Package", ole.ProgId!.Value);
            Assert.IsType<EmbeddedObjectPart>(package.PresentationPart.SlideParts.Single().GetPartById(ole.Id!.Value!));
        }
        var read = Read(buffer).Slides[0].Elements.OfType<ObjectElement>().Select(o => o.Content).OfType<PackagedObject>().Single();
        Assert.Equal("application/vnd.oasis.opendocument.spreadsheet", read.MediaType);
        Assert.Equal("Range.ods", read.FileName);
        Assert.Equal(ods, read.Data.ToArray());
    }
}
