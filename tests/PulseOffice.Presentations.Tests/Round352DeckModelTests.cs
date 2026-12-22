using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round352DeckModelTests
{
    private readonly SlideMaster _master = new MasterFactory().CreateStandard(new ThemeCatalog().Default);

    [Fact]
    public void Album_pictures_start_below_the_layout_title()
    {
        var album = new PhotoAlbum();
        var layout = _master.Template(SlideLayout.TitleOnly);
        var title = layout.Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Title);
        var pages = album.Pages(album.Area(SlideSize.Standard, layout), [0.7, 1.5], 2);

        Assert.All(pages[0].Frames, frame => Assert.True(frame.Top.Value >= title.Bounds.Top.Value + title.Bounds.Height.Value));
    }

    [Fact]
    public void Replace_fonts_lists_and_replaces_the_theme_fonts()
    {
        var deck = new Presentation { Master = _master, Theme = _master.Theme };
        var replacement = new DeckFontReplacement();
        var font = deck.Theme.Fonts.Minor;

        Assert.Contains(font, replacement.Used(deck));
        Assert.NotEqual(font, replacement.Replace(deck.Theme, font, "Serif Test").Fonts.Minor);
        Assert.Equal("Serif Test", replacement.Replace(_master, font, "Serif Test").Theme.Fonts.Minor);
    }

    [Fact]
    public void The_outline_shows_the_subtitle_of_a_title_slide()
    {
        var slide = new SlideFactory().Create("s1", _master, SlideLayout.TitleSlide);
        var subtitle = slide.Placeholder(PlaceholderRole.Subtitle)!;
        slide.Replace(subtitle with { Text = subtitle.Text.WithPlainText("Pasted words") });

        Assert.Contains("\tPasted words", new DeckOutlineText().Render([slide]), StringComparison.Ordinal);
    }

    [Fact]
    public void Slides_made_from_a_layout_carry_its_placeholder_indexes_and_skip_its_footers()
    {
        var layout = _master.Template(SlideLayout.Comparison) is var comparison
            ? comparison with { Placeholders = [.. comparison.Placeholders, new PlaceholderTemplate(PlaceholderRole.Body, default(DocumentRect), new TextParagraph(string.Empty)) { Slot = new PlaceholderSlot("ftr", 11) }] }
            : null!;
        var slide = new SlideFactory().Create("s1", layout);
        var indexes = slide.Elements.OfType<TextElement>().Select(element => element.Text.Slot?.Index).Where(index => index is not null).ToList();

        Assert.Equal(4, indexes.Count);
        Assert.Equal(indexes.Count, indexes.Distinct().Count());
        Assert.DoesNotContain(slide.Elements.OfType<TextElement>(), element => element.Text.Slot?.IsChrome == true);
    }
}
