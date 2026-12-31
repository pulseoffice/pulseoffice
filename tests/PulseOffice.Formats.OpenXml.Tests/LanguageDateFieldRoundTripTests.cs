using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;
using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class LanguageDateFieldRoundTripTests
{
    private static readonly XNamespace Number = "urn:oasis:names:tc:opendocument:xmlns:datastyle:1.0";

    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private Presentation Deck(string? format)
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank));
        deck.Slides[0].Add(new TextElement
        {
            Id = "t",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(9), Twip.FromCentimeters(2)),
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph("x") { Runs = [new TextRun("x") { Field = TextFieldKind.Date, FieldDetail = new FieldDetail { Format = format } }] }]),
        });
        return deck;
    }

    private MemoryStream Odp(Presentation deck)
    {
        var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);
        stream.Position = 0;
        return stream;
    }

    private string? Format(Presentation deck) =>
        deck.Slides[0].Elements.OfType<TextElement>().Single().Text.Paragraphs[0].Runs.Single(run => run.Field == TextFieldKind.Date).FieldDetail?.Format;

    private XElement DateStyle(Stream odp)
    {
        using var archive = new ZipArchive(odp, ZipArchiveMode.Read, leaveOpen: true);
        using var content = archive.GetEntry("content.xml")!.Open();
        var style = XDocument.Load(content).Descendants(Number + "date-style").Single();
        odp.Position = 0;
        return style;
    }

    [Theory]
    [InlineData("datetime3")]
    [InlineData("datetime6")]
    public void A_date_that_follows_the_language_does_so_in_both_formats(string type)
    {
        var pattern = new DateFieldFormats().PatternOf(type);
        using var odp = Odp(Deck(pattern));

        Assert.Equal("true", (string?)DateStyle(odp).Attribute(Number + "automatic-order"));
        var read = new OdpReader(_themes, _masters).Read(odp).Value!;
        Assert.Equal(pattern, Format(read));

        using var pptx = new MemoryStream();
        Assert.True(new PptxWriter().Write(read, pptx).Succeeded);
        pptx.Position = 0;
        using (var package = PresentationDocument.Open(pptx, false))
            Assert.Equal(type, package.PresentationPart!.SlideParts.Single().Slide!.Descendants<D.Field>().Single().Type?.Value);
        pptx.Position = 0;
        Assert.Equal(pattern, Format(new PptxReader(_themes, _masters).Read(pptx).Value!));
    }

    [Theory]
    [InlineData("d MMMM yyyy")]
    [InlineData("MMMM yy")]
    public void A_fixed_date_pattern_stays_fixed(string pattern)
    {
        using var odp = Odp(Deck(pattern));

        Assert.Null(DateStyle(odp).Attribute(Number + "automatic-order"));
        var read = Format(new OdpReader(_themes, _masters).Read(odp).Value!);
        Assert.Equal(pattern, read);
        Assert.False(new DateFieldFormats().Reaches(TextFieldKind.Date, read));
    }
}
