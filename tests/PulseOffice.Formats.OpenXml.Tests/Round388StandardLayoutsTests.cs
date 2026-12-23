using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round388StandardLayoutsTests
{
    [Fact]
    public void Standard_layouts_read_back_from_pptx_raise_no_layout_diagnostic_in_odp()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var deck = new Presentation { Theme = themes.Default, Master = masters.CreateStandard(themes.Default) };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.TitleSlide));
        using var stream = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, stream).Succeeded);
        stream.Position = 0;

        var back = new PptxReader(themes, masters).Read(stream).Value!;

        Assert.DoesNotContain("ODP022", new OdpWriter().CheckFidelity(back).Losses.Select(loss => loss.Code));
    }
}
