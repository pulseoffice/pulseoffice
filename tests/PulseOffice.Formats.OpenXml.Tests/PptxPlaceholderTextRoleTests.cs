using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxPlaceholderTextRoleTests
{
    private readonly ThemeCatalog _themes = new();
    private readonly MasterFactory _masters = new();

    private MemoryStream Written(SlideLayout layout)
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, layout));
        return Written(deck);
    }

    private static MemoryStream Written(Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    private Presentation Read(Stream stream) => new PptxReader(_themes, _masters).Read(stream).Value!;

    [Theory]
    [InlineData(SlideLayout.Comparison)]
    [InlineData(SlideLayout.ContentWithCaption)]
    [InlineData(SlideLayout.PictureWithCaption)]
    [InlineData(SlideLayout.CenteredText)]
    [InlineData(SlideLayout.TwoContent)]
    public void Placeholders_of_a_slide_keep_their_role(SlideLayout layout)
    {
        using var buffer = Written(layout);
        var roles = _masters.CreateStandard(_themes.Default).Template(layout).Placeholders.Select(placeholder => placeholder.Role).Order();
        Assert.Equal(roles, Read(buffer).Slides[0].Elements.OfType<TextElement>().Select(element => element.Text.Role).Order());
    }

    [Fact]
    public void Text_and_content_placeholders_numbered_as_other_applications_do_keep_type_and_index()
    {
        using var buffer = Written(SlideLayout.Comparison);
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var slide = document.PresentationPart!.SlideParts.Single();
            foreach (var root in new[] { slide.RootElement!, slide.SlideLayoutPart!.RootElement! })
                foreach (var placeholder in root.Descendants<P.PlaceholderShape>().Where(entry => entry.Index?.Value is 2 or 3 or 4))
                    switch (placeholder.Index!.Value)
                    {
                        case 2: placeholder.Index = 3; break;
                        case 3: placeholder.Index = 2; placeholder.Type = null; break;
                        default: placeholder.Type = P.PlaceholderValues.Table; break;
                    }
        }
        buffer.Position = 0;
        var read = Read(buffer);
        (PlaceholderRole, string?, uint?)[] expected =
            [(PlaceholderRole.Text, "body", 1), (PlaceholderRole.Text, "body", 3), (PlaceholderRole.Body, "obj", 2), (PlaceholderRole.Body, "tbl", 4)];
        Assert.Equal(expected, Slots(read));
        using var again = Written(read);
        Assert.Equal(expected, Slots(Read(again)));
    }

    private static IEnumerable<(PlaceholderRole, string?, uint?)> Slots(Presentation deck) =>
        deck.Slides[0].Elements.OfType<TextElement>().Where(element => element.Text.Role != PlaceholderRole.Title)
            .Select(element => (element.Text.Role, element.Text.Slot?.Kind, element.Text.Slot?.Index));
}
