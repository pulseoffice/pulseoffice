using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round352OdpPlaceholderTests
{
    private static readonly XNamespace Presentation = "urn:oasis:names:tc:opendocument:xmlns:presentation:1.0";
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private PulseOffice.Presentations.Presentation Deck()
    {
        var master = _masters.CreateStandard(_themes.Default) with { Name = "Title Slide" };
        var deck = new PulseOffice.Presentations.Presentation { Theme = _themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleOnly);
        slide.Add(new TextElement
        {
            Id = "picture",
            Bounds = new PulseOffice.Foundation.Units.DocumentRect(new(1000), new(3000), new(4000), new(3000)),
            Text = new RichText(PlaceholderRole.Picture, []) { Slot = new PlaceholderSlot("pic", 1) },
        });
        slide.Notes = "Speak";
        deck.AddExisting(slide);
        return deck;
    }

    private MemoryStream Odp(PulseOffice.Presentations.Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    [Fact]
    public void Empty_picture_placeholders_notes_numbers_and_the_first_master_name_survive()
    {
        using var buffer = Odp(Deck());
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var stream = zip.GetEntry("content.xml")!.Open();
            var content = XDocument.Load(stream);
            Assert.Contains(content.Descendants(), element => (string?)element.Attribute(Presentation + "class") == "graphic" && (string?)element.Attribute(Presentation + "placeholder") == "true" && !element.HasElements);
            Assert.Contains(content.Descendants(Presentation + "notes").Elements(), element => (string?)element.Attribute(Presentation + "class") == "page-number");
        }
        buffer.Position = 0;
        var read = new OdpReader(_themes, _masters).Read(buffer).Value!;

        Assert.Contains(read.Slides[0].Elements.OfType<TextElement>(), element => element.Text.Role == PlaceholderRole.Picture && element.Text.Slot?.Kind == "pic" && element.Text.Slot.Index == 1);
        Assert.Equal("Title Slide", read.Master.Name);
    }
}
