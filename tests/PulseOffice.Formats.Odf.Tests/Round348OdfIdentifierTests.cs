using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Packaging;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round348OdfIdentifierTests
{
    private static readonly XNamespace Draw = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";
    private const string Hex = "3f2a9c0d4e5b4a6c8d7e9f0a1b2c3d4e";

    [Theory]
    [InlineData(Hex)]
    [InlineData("1")]
    [InlineData("a:b c")]
    [InlineData("pulse-id-x")]
    [InlineData("_x0031_")]
    public void Encoded_identifiers_are_names_and_decode_back(string identifier)
    {
        var filter = new XmlIdentifierFilter();
        var encoded = filter.Encode(identifier);
        XmlConvert.VerifyNCName(encoded);
        Assert.Equal(identifier, filter.Decode(encoded));
    }

    [Fact]
    public void Every_identifier_written_to_odp_and_odt_is_a_name()
    {
        var master = new MasterFactory().CreateStandard(new ThemeCatalog().Find("Slate")!);
        var deck = new Presentation { Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleOnly);
        var title = slide.Placeholder(PlaceholderRole.Title)!;
        slide.Add(title with { Id = Hex });
        deck.AddExisting(slide);
        using var presentation = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, presentation).Succeeded);

        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([new ParagraphBlock(Hex, "Testo")]);
        using var text = new MemoryStream();
        Assert.True(new PulseOffice.Formats.Odf.Odt.OdtWriter().Write(document, text).Succeeded);

        var identifiers = Identifiers(presentation).Concat(Identifiers(text)).ToList();
        Assert.Contains(identifiers, value => value.EndsWith(Hex, StringComparison.Ordinal));
        foreach (var value in identifiers) XmlConvert.VerifyNCName(value);
    }

    private static IEnumerable<string> Identifiers(MemoryStream stream)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        using var content = archive.GetEntry("content.xml")!.Open();
        return XDocument.Load(content).Descendants().Attributes()
            .Where(attribute => attribute.Name == XNamespace.Xml + "id" || attribute.Name == Draw + "id")
            .Select(attribute => attribute.Value).ToList();
    }
}
