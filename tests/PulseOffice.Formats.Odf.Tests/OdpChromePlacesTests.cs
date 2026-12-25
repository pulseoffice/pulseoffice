using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdpChromePlacesTests
{
    private readonly SlideChromePlaces _places = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Places_of_master_and_layout_survive(bool rightToLeft)
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var number = _places.Standard(ChromeKind.Number, SlideSize.Standard) with { Bounds = new DocumentRect(new Twip(600), new Twip(300), new Twip(2400), new Twip(420)) };
        var footer = _places.Standard(ChromeKind.Footer, SlideSize.Standard);
        footer = footer with { Bounds = number.Bounds with { Top = new Twip(5000) }, Seed = footer.Seed with { Align = TextAlign.Right, FontSize = 16, Direction = rightToLeft ? TextDirection.RightToLeft : null } };
        var master = masters.CreateStandard(themes.Default, SlideSize.Standard);
        if (rightToLeft) master = new MasterDirection().RightToLeft(master, SlideSize.Standard);
        master = master with
        {
            Chrome = [.. master.Chrome.Where(place => _places.KindOf(place.Slot) != ChromeKind.Number), number],
            Layouts = [.. master.Layouts.Select(layout => layout.Kind == SlideLayout.TitleOnly ? layout with { Placeholders = [.. layout.Placeholders, footer] } : layout)],
        };
        var deck = new Presentation { Theme = themes.Default, Master = master, Size = SlideSize.Standard };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleOnly));
        deck.HeaderFooter = new HeaderFooterSettings { ShowDate = true, ShowFooter = true, FooterText = "Foot", ShowSlideNumber = true, ShowOnTitleSlide = true };
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var back = new OdpReader(themes, masters).Read(buffer).Value!;

        var titleOnly = back.Master.Template(SlideLayout.TitleOnly);
        Near(number.Bounds, _places.Of(back.Master, titleOnly, ChromeKind.Number, back.Size).Bounds);
        var read = _places.Of(back.Master, titleOnly, ChromeKind.Footer, back.Size);
        Near(footer.Bounds, read.Bounds);
        Assert.Equal((TextAlign.Right, 16.0, false), (read.Seed.Align, read.Seed.FontSize, read.Seed.Bullet));
        Assert.NotEqual(footer.Bounds, _places.Of(back.Master, back.Master.Template(SlideLayout.Blank), ChromeKind.Footer, back.Size).Bounds);
        var date = _places.OfMaster(back.Master, ChromeKind.Date, back.Size);
        Assert.Equal(rightToLeft, date.Bounds.Left.Value > back.Size.Width.Value / 2);
        Assert.Equal((TextAlign.Left, rightToLeft ? TextDirection.RightToLeft : null), (date.Seed.Align, date.Seed.Direction));
        Assert.Null(date.Seed.ColorRole);
        Assert.DoesNotContain(back.Slides[0].Elements.OfType<TextElement>(), element => element.Text.Slot?.IsChrome == true);
    }

    private void Near(DocumentRect expected, DocumentRect actual)
    {
        Assert.InRange(actual.Left.Value, expected.Left.Value - 2, expected.Left.Value + 2);
        Assert.InRange(actual.Top.Value, expected.Top.Value - 2, expected.Top.Value + 2);
        Assert.InRange(actual.Width.Value, expected.Width.Value - 2, expected.Width.Value + 2);
    }
}
