using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409ShapeLookFixture
{
    public const string Namespaces =
        "xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";

    public static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAFElEQVR4nGP4z8Dwn4GBgYGJAQoAHxcCAp0Wv8QAAAAASUVORK5CYII=");

    public IThemeCatalog Themes { get; } = new ThemeCatalog();

    public IMasterFactory Masters { get; } = new MasterFactory();

    public Presentation Empty()
    {
        var theme = Themes.Default;
        var deck = new Presentation { Theme = theme, Master = Masters.CreateStandard(theme) };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        return deck;
    }

    public Presentation Foreign(params string[] shapes) => Foreign(shapes, picture: false);

    public Presentation Foreign(IReadOnlyList<string> shapes, bool picture)
    {
        using var stream = new MemoryStream();
        if (!new PptxWriter().Write(Empty(), stream).Succeeded) throw new InvalidOperationException("The sample deck could not be written.");
        stream.Position = 0;
        using (var document = PresentationDocument.Open(stream, true))
        {
            var slide = document.PresentationPart!.SlideParts.First();
            var relationship = string.Empty;
            if (picture)
            {
                var image = slide.AddImagePart(ImagePartType.Png);
                using (var data = image.GetStream(FileMode.Create)) data.Write(Png);
                relationship = slide.GetIdOfPart(image);
            }
            var tree = slide.Slide!.CommonSlideData!.ShapeTree!;
            foreach (var xml in shapes)
                tree.Append(xml.Contains("<p:grpSp", StringComparison.Ordinal) ? new P.GroupShape(xml.Replace("{rel}", relationship, StringComparison.Ordinal))
                    : xml.Contains("<p:pic", StringComparison.Ordinal) ? new P.Picture(xml.Replace("{rel}", relationship, StringComparison.Ordinal))
                    : new P.Shape(xml.Replace("{rel}", relationship, StringComparison.Ordinal)));
        }
        stream.Position = 0;
        return new PptxReader(Themes, Masters).Read(stream).Value!;
    }

    public Presentation ThroughPptx(Presentation deck) => ThroughPptx(deck, out _);

    public Presentation ThroughPptx(Presentation deck, out string slideXml)
    {
        using var stream = new MemoryStream();
        if (!new PptxWriter().Write(deck, stream).Succeeded) throw new InvalidOperationException("The deck could not be written as PPTX.");
        stream.Position = 0;
        using (var document = PresentationDocument.Open(stream, false))
            slideXml = document.PresentationPart!.SlideParts.First().Slide!.OuterXml;
        stream.Position = 0;
        return new PptxReader(Themes, Masters).Read(stream).Value!;
    }

    public Presentation ThroughOdp(Presentation deck) => ThroughOdp(deck, out _);

    public Presentation ThroughOdp(Presentation deck, out string stylesAndContent)
    {
        using var stream = new MemoryStream();
        if (!new OdpWriter().Write(deck, stream).Succeeded) throw new InvalidOperationException("The deck could not be written as ODP.");
        stream.Position = 0;
        using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true))
            stylesAndContent = string.Concat(new[] { "styles.xml", "content.xml" }.Select(name => new StreamReader(archive.GetEntry(name)!.Open()).ReadToEnd()));
        stream.Position = 0;
        return new OdpReader(Themes, Masters).Read(stream).Value!;
    }

    public static string Box(uint id, string name, string properties, string body = "<a:bodyPr/>", string text = "Text", bool textBox = false) =>
        $"<p:sp {Namespaces}><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"{name}\"/><p:cNvSpPr{(textBox ? " txBox=\"1\"" : string.Empty)}/><p:nvPr/></p:nvSpPr>"
        + $"<p:spPr><a:xfrm><a:off x=\"914400\" y=\"914400\"/><a:ext cx=\"1828800\" cy=\"914400\"/></a:xfrm>{properties}</p:spPr>"
        + $"<p:txBody>{body}<a:lstStyle/><a:p><a:r><a:rPr lang=\"en-US\"/><a:t>{text}</a:t></a:r></a:p></p:txBody></p:sp>";
}
