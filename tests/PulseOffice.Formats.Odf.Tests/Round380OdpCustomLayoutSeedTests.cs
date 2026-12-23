using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round380OdpCustomLayoutSeedTests
{
    [Fact]
    public void A_custom_layout_keeps_the_text_format_of_its_placeholders()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Light")!;
        var master = masters.CreateStandard(theme);
        var basis = master.Template(SlideLayout.TitleAndContent);
        var custom = basis with
        {
            Id = "layout.custom.1",
            Name = "Mine",
            Placeholders = [.. basis.Placeholders.Select(placeholder => placeholder.Role == PlaceholderRole.Body
                ? placeholder with { Seed = placeholder.Seed with { Bold = true, Italic = true, FontSize = 31, Align = TextAlign.Center } }
                : placeholder)],
        };
        var deck = new Presentation { Theme = theme, Master = master with { Layouts = [.. master.Layouts, custom] } };

        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        var back = new OdpReader(themes, masters).Read(buffer).Value!;

        var mine = Assert.Single(back.Master.Layouts, layout => layout.Id == "layout.custom.1");
        var body = mine.Placeholders.Single(placeholder => placeholder.Role == PlaceholderRole.Body).Seed;
        Assert.True(body.Bold);
        Assert.True(body.Italic);
        Assert.Equal(31, body.FontSize);
        Assert.Equal(TextAlign.Center, body.Align);
        Assert.False(back.Master.Template(SlideLayout.TitleAndContent).Placeholders.Single(placeholder => placeholder.Role == PlaceholderRole.Body).Seed.Bold);
    }
}
