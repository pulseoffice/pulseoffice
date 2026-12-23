using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round396MasterAndSectionModelTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    [Fact]
    public void A_new_theme_keeps_layout_geometry_custom_layouts_styles_and_user_objects_and_swaps_the_decoration()
    {
        var from = _themes.Themes.First(theme => theme.Decoration != ThemeDecorationKind.None);
        var to = _themes.Themes.First(theme => theme.Decoration != ThemeDecorationKind.None && theme.Decoration != from.Decoration);
        var master = _masters.CreateStandard(from);
        var layout = master.Template(SlideLayout.TitleAndContent);
        var moved = new DocumentRect(new Twip(100), new Twip(2000), new Twip(5000), new Twip(900));
        var logo = new ObjectElement { Id = "logo", Bounds = new DocumentRect(new Twip(10), new Twip(10), new Twip(400), new Twip(400)), Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = "logo", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Ellipse } };
        var edited = new MasterEditing().WithPlaceholderBoundsAt(master, layout.Id, 0, moved);
        edited = new MasterEditing().WithPlaceholderSeedAt(edited, layout.Id, 0, layout.Placeholders[0].Seed with { Italic = true });
        edited = new SlideLayoutCatalog().Duplicate(edited, layout.Id, "Mine").Master with { Name = "Ours", Objects = [.. edited.Objects, logo] };

        var themed = _masters.Rethemed(edited, to, SlideSize.Widescreen);

        Assert.Equal(to, themed.Theme);
        Assert.Equal("Ours", themed.Name);
        Assert.Equal(moved, themed.Template(SlideLayout.TitleAndContent).Placeholders[0].Bounds);
        Assert.True(themed.Template(SlideLayout.TitleAndContent).Placeholders[0].Seed.Italic);
        Assert.Contains(themed.Layouts, each => each.Name == "Mine");
        Assert.Contains(themed.Objects, element => element.Id == "logo");
        var fresh = _masters.CreateStandard(to);
        Assert.Equal(fresh.Objects.Count + 1, themed.Objects.Count);
        Assert.All(fresh.Objects, decoration => Assert.Contains(themed.Objects, element => element.Id == decoration.Id && element.Bounds == decoration.Bounds));
    }

    [Fact]
    public void A_master_without_layouts_takes_the_standard_layouts_of_the_new_theme()
    {
        var to = _themes.Themes.First(theme => theme.Decoration != ThemeDecorationKind.None);
        var bare = new Presentation().Master;

        var themed = _masters.Rethemed(bare, to, SlideSize.Widescreen);

        Assert.Equal(_masters.CreateStandard(to).Layouts.Select(layout => layout.Kind), themed.Layouts.Select(layout => layout.Kind));
        Assert.NotEmpty(themed.Template(SlideLayout.TitleSlide).Placeholders);
    }

    [Fact]
    public void Placeholders_and_layouts_are_added_and_removed_on_the_master()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var layout = master.Template(SlideLayout.TitleOnly);
        var editing = new MasterEditing();

        var picture = editing.NewPlaceholder(master, PlaceholderRole.Picture, SlideSize.Widescreen);
        var added = editing.WithPlaceholderAdded(master, layout.Id, picture);
        Assert.Equal(PlaceholderRole.Picture, added.Template(SlideLayout.TitleOnly).Placeholders[^1].Role);
        Assert.False(added.Template(SlideLayout.TitleOnly).Placeholders[^1].Seed.Bullet);
        var removed = editing.WithPlaceholderRemovedAt(added, layout.Id, added.Template(SlideLayout.TitleOnly).Placeholders.Count - 1);
        Assert.Equal(layout.Placeholders.Count, removed.Template(SlideLayout.TitleOnly).Placeholders.Count);

        var blank = new SlideLayoutCatalog().AddBlank(master, "Logo page");
        Assert.Equal("Logo page", blank.Copy.Name);
        Assert.False(new SlideLayoutCatalog().IsStandard(blank.Master, blank.Copy));
        Assert.Single(blank.Copy.Placeholders, placeholder => placeholder.Role == PlaceholderRole.Title);
    }

    private static Presentation Sectioned(out Slide first, out Slide third)
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        for (var i = 0; i < 4; i++) deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        first = deck.Slides[0];
        third = deck.Slides[2];
        first.SectionName = "A";
        third.SectionName = "B";
        deck.EmptySections.Add(new EmptySection("C", "c", null));
        return deck;
    }

    [Fact]
    public void Moving_a_section_moves_its_slides_as_a_block_and_keeps_empty_sections_in_order()
    {
        var deck = Sectioned(out var first, out var third);
        var reordering = new SectionReordering();

        Assert.False(reordering.CanMove(deck, 0, -1));
        var moved = reordering.Moved(deck, 1, -1)!;
        Assert.Equal(new[] { third, deck.Slides[3], first, deck.Slides[1] }, moved.Slides);
        Assert.Equal(new EmptySection("C", "c", null), Assert.Single(moved.EmptySections));

        var empty = reordering.Moved(deck, 2, -1)!;
        Assert.Equal(deck.Slides, empty.Slides);
        Assert.Equal(third.Id, Assert.Single(empty.EmptySections).BeforeSlideId);
    }
}
