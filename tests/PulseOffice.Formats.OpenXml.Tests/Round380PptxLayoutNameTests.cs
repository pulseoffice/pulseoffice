using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round380PptxLayoutNameTests
{
    [Fact]
    public void Standard_layouts_are_written_with_readable_names_and_read_back_as_standard()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Light")!;
        var deck = new Presentation { Theme = theme, Master = masters.CreateStandard(theme) };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.TitleAndContent));

        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using (var document = PresentationDocument.Open(buffer, false))
        {
            var names = document.PresentationPart!.SlideMasterParts.SelectMany(master => master.SlideLayoutParts)
                .Select(layout => layout.SlideLayout!.CommonSlideData!.Name!.Value).ToList();
            Assert.Contains("Title and Content", names);
            Assert.DoesNotContain("TitleAndContent", names);
        }

        buffer.Position = 0;
        var back = new PptxReader(themes, masters).Read(buffer).Value!;
        Assert.False(back.Master.Template(SlideLayout.TitleAndContent).HasOwnName);
    }
}
