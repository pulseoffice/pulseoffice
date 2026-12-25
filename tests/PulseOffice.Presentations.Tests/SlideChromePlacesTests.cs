using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class SlideChromePlacesTests
{
    private readonly SlideChromePlaces _places = new();
    private readonly SlideMaster _master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);

    private PlaceholderTemplate Moved(ChromeKind kind, int left) =>
        _places.Standard(kind, SlideSize.Widescreen) with { Bounds = new DocumentRect(new Twip(left), new Twip(100), new Twip(2000), new Twip(400)) };

    [Fact]
    public void The_layout_wins_over_the_master_and_the_master_over_the_standard_place()
    {
        var layout = _master.Template(SlideLayout.TitleOnly);
        var master = _master with { Chrome = [Moved(ChromeKind.Number, 500), Moved(ChromeKind.Date, 700)] };
        var own = layout with { Placeholders = [.. layout.Placeholders, Moved(ChromeKind.Number, 900)] };

        Assert.Equal(900, _places.Of(master, own, ChromeKind.Number, SlideSize.Widescreen).Bounds.Left.Value);
        Assert.Equal(700, _places.Of(master, own, ChromeKind.Date, SlideSize.Widescreen).Bounds.Left.Value);
        Assert.Equal(_places.Standard(ChromeKind.Footer, SlideSize.Widescreen), _places.Of(master, own, ChromeKind.Footer, SlideSize.Widescreen));
    }

    [Fact]
    public void A_right_to_left_master_swaps_date_and_number_and_keeps_doing_so_when_themed_and_resized()
    {
        var directed = new MasterDirection().RightToLeft(_master, SlideSize.Widescreen);
        var date = _places.OfMaster(directed, ChromeKind.Date, SlideSize.Widescreen);
        var number = _places.Standard(ChromeKind.Number, SlideSize.Widescreen);

        Assert.InRange(date.Bounds.Left.Value, number.Bounds.Left.Value - 2, number.Bounds.Left.Value + 2);
        Assert.Equal(TextDirection.RightToLeft, date.Seed.Direction);

        var few = directed with { Layouts = [directed.Template(SlideLayout.TitleOnly)] };
        var themed = new MasterFactory().Rethemed(few, new ThemeCatalog().Themes[1], SlideSize.Widescreen);
        Assert.All(themed.Layouts.SelectMany(layout => layout.Placeholders), placeholder => Assert.Equal(TextDirection.RightToLeft, placeholder.Seed.Direction));
        Assert.Equal(few.Chrome, themed.Chrome);

        var resized = new SlideResize().Fit(directed, SlideSize.Widescreen, SlideSize.Standard);
        var narrow = _places.OfMaster(resized, ChromeKind.Date, SlideSize.Standard).Bounds;
        Assert.InRange(narrow.Left.Value + narrow.Width.Value, SlideSize.Standard.Width.Value * 9 / 10, SlideSize.Standard.Width.Value);
    }
}
