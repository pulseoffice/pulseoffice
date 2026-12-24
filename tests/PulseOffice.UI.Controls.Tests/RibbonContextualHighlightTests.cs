using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RibbonContextualHighlightTests
{
    private static readonly ContextualTabLooks Looks = new(new WcagColorContrast());

    private static PaletteVariant Variant(bool dark) => dark ? PaletteVariant.Dark : PaletteVariant.Light;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void A_contextual_tab_is_tinted_banded_and_inked_with_its_accent_when_not_selected(bool dark, bool hovered)
    {
        var tab = new RibbonTab("Picture", []) { IsContextual = true, AccentHex = "#DC2626" };

        var look = Assert.IsType<ContextualTabLook>(Looks.For(tab, selected: false, hovered, Variant(dark)));

        Assert.Equal(Color.Parse("#DC2626"), look.Band);
        Assert.Equal((0xDC, 0x26, 0x26), (look.Tint.R, look.Tint.G, look.Tint.B));
        Assert.InRange(look.Tint.A, 20, 90);
        Assert.True(look.Text.R > look.Text.G + 80 && look.Text.G == look.Text.B);
        if (dark) Assert.True(look.Text.G > 0x26);
        Assert.Null(Looks.For(new RibbonTab("Home", []), false, hovered, Variant(dark)));
    }

    [Fact]
    public void Hovering_a_contextual_tab_deepens_its_tint()
    {
        var tab = new RibbonTab("Table", []) { IsContextual = true, AccentHex = "#2563EB" };
        Assert.True(Looks.For(tab, false, true, PaletteVariant.Light)!.Tint.A > Looks.For(tab, false, false, PaletteVariant.Light)!.Tint.A);
    }

    [Fact]
    public Task Opening_one_section_collapses_the_others() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var accordion = new ExpanderAccordion();
        var first = accordion.Add(new Expander { IsExpanded = true });
        var second = accordion.Add(new Expander { IsExpanded = true });
        var third = accordion.Add(new Expander());
        Assert.True(first.IsExpanded);
        Assert.False(second.IsExpanded);

        third.IsExpanded = true;

        Assert.Equal([third], accordion.Members.Where(member => member.IsExpanded));
    }, CancellationToken.None);
}
