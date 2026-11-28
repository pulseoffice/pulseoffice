using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxDirectTestFixesTests
{
    private const string Namespaces = "xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\"";

    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private byte[] Blank()
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, SlideLayout.Blank));
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private Presentation ReadWith(string shapes)
    {
        var buffer = new MemoryStream();
        buffer.Write(Blank());
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var tree = document.PresentationPart!.SlideParts.First().Slide!.CommonSlideData!.ShapeTree!;
            var source = new P.ShapeTree($"<p:spTree {Namespaces}>{shapes}</p:spTree>");
            var children = source.ChildElements.ToList();
            source.RemoveAllChildren();
            tree.Append(children);
        }
        buffer.Position = 0;
        return new PptxReader(_themes, _masters).Read(buffer).Value!;
    }

    private static string Rectangle(int id, string flags, string style) =>
        $"<p:sp><p:nvSpPr><p:cNvPr id=\"{id}\" name=\"r{id}\"/><p:cNvSpPr{flags}/><p:nvPr/></p:nvSpPr><p:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"914400\" cy=\"914400\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom><a:solidFill><a:srgbClr val=\"D50E7C\"/></a:solidFill></p:spPr>{style}<p:txBody><a:bodyPr/><a:lstStyle/><a:p><a:r><a:t>text {id}</a:t></a:r></a:p></p:txBody></p:sp>";

    [Fact]
    public void A_filled_rectangle_autoshape_with_text_is_read_as_a_shape_and_a_filled_text_box_as_text()
    {
        const string style = "<p:style><a:lnRef idx=\"1\"><a:schemeClr val=\"accent1\"/></a:lnRef><a:fillRef idx=\"3\"><a:schemeClr val=\"accent1\"/></a:fillRef><a:effectRef idx=\"2\"><a:schemeClr val=\"accent1\"/></a:effectRef><a:fontRef idx=\"minor\"><a:schemeClr val=\"lt1\"/></a:fontRef></p:style>";
        var slide = ReadWith(Rectangle(20, string.Empty, style) + Rectangle(21, " txBox=\"1\"", style)).Slides[0];

        Assert.Contains(slide.Elements, element => element is ObjectElement { Content: ShapeObject { Shape: ShapeKind.Rectangle, Text: "text 20" } });
        Assert.Contains(slide.Elements, element => element is TextElement text && text.Text.PlainText.Contains("text 21", StringComparison.Ordinal));
    }
}
