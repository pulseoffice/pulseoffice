using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round357OdpThemeTests
{
    [Fact]
    public void A_changed_theme_and_the_colour_roles_of_placeholder_text_survive_odp()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var slate = themes.Find("Slate")!;
        var theme = slate with { Colors = slate.Colors with { Accent1 = 0xFF123456 }, Fonts = new FontScheme { Major = "Georgia", Minor = "Verdana" } };
        var deck = new Presentation { Theme = theme, Master = masters.CreateStandard(theme) };
        var writer = new OdpWriter();
        using var buffer = new MemoryStream();
        Assert.True(writer.Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var back = new OdpReader(themes, masters).Read(buffer).Value!;

        Assert.Equal(0xFF123456u, back.Theme.Colors.Accent1);
        Assert.Equal("Georgia", back.Theme.Fonts.Major);
        Assert.Equal("Verdana", back.Theme.Fonts.Minor);
        Assert.Contains(back.Master.Layouts.SelectMany(layout => layout.Placeholders), placeholder => placeholder.Seed.ColorRole is not null && placeholder.Seed.Color is null);
        Assert.DoesNotContain(writer.CheckFidelity(deck).Losses, loss => loss.Code == "ODP010");
    }
}
