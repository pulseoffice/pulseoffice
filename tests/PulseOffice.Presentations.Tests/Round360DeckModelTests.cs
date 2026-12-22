using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round360DeckModelTests
{
    private readonly Theme _theme = new ThemeCatalog().Default;
    private readonly ISlideFactory _slides = new SlideFactory();

    private SlideMaster Master() => new MasterFactory().CreateStandard(_theme);

    private static SlideLayoutTemplate Customised(SlideLayoutTemplate template, Func<TextParagraph, TextParagraph> title) => template with
    {
        Id = "agenda",
        Name = "Agenda",
        Placeholders = [.. template.Placeholders.Select(placeholder => placeholder.Role == PlaceholderRole.Title ? placeholder with { Seed = title(placeholder.Seed) } : placeholder)],
    };

    [Fact]
    public void ApplyingACustomisedLayoutGivesTheTitleTheLayoutFormatting()
    {
        var master = Master();
        var agenda = Customised(master.Template(SlideLayout.TitleAndContent), seed => seed with { Italic = true, FontSize = 40, Align = TextAlign.Center });
        var edited = master with { Layouts = [.. master.Layouts, agenda] };
        var slide = _slides.Create("s1", master, SlideLayout.TitleAndContent);
        var title = slide.Placeholder(PlaceholderRole.Title)!;
        slide.Replace(title with { Text = title.Text.WithPlainText("Parte uno") });

        var paragraph = _slides.Relayout(slide, edited, agenda).Placeholder(PlaceholderRole.Title)!.Text.Paragraphs[0];

        Assert.Equal("Parte uno", paragraph.Text);
        Assert.True(paragraph.Italic);
        Assert.Equal(40, paragraph.FontSize);
        Assert.Equal(TextAlign.Center, paragraph.Align);
    }

    [Fact]
    public void DirectFormattingSurvivesTheNewLayout()
    {
        var master = Master();
        var agenda = Customised(master.Template(SlideLayout.TitleAndContent), seed => seed with { FontSize = 40 });
        var slide = _slides.Create("s1", master, SlideLayout.TitleAndContent);
        var title = slide.Placeholder(PlaceholderRole.Title)!;
        slide.Replace(title with { Text = title.Text with { Paragraphs = [title.Text.Paragraphs[0] with { Text = "Mio", FontSize = 13 }] } });

        Assert.Equal(13, _slides.Relayout(slide, master with { Layouts = [.. master.Layouts, agenda] }, agenda).Placeholder(PlaceholderRole.Title)!.Text.Paragraphs[0].FontSize);
    }

    [Fact]
    public void LayoutPromptTextIsAHintNotSlideContent()
    {
        var agenda = Customised(Master().Template(SlideLayout.TitleAndContent), seed => seed with { Text = "Scrivi l'agenda" });

        var title = _slides.Create("s1", agenda).Placeholder(PlaceholderRole.Title)!;

        Assert.Equal(string.Empty, title.Text.PlainText);
        Assert.Equal("Scrivi l'agenda", title.Prompt);
    }

    [Fact]
    public void ThreeSlideHandoutsKeepRuledNotesBesideEachSlide()
    {
        var layout = new HandoutLayout();
        var cells = layout.Cells(3);
        var notes = layout.NoteAreas(3);

        Assert.Equal(3, notes.Count);
        Assert.All(cells.Zip(notes), pair => Assert.True(pair.Second.X >= pair.First.X + pair.First.Width && pair.Second.X + pair.Second.Width <= 1));
        Assert.Empty(layout.NoteAreas(6));
    }

    [Fact]
    public void OutlineBodyParagraphsTakeThePlaceholderBullets()
    {
        var deck = new Presentation { Theme = _theme, Master = Master() };

        new OutlineDeckBuilder(_slides).Fill(deck, [new OutlineLine(1, "Parte uno"), new OutlineLine(2, "Concetti")]);

        Assert.True(deck.Slides[0].Placeholder(PlaceholderRole.Body)!.Text.Paragraphs[0].Bullet);
    }

    [Fact]
    public void MorphMatchesPlaceholdersAndTweensTheirBounds()
    {
        var master = Master();
        var from = _slides.Create("a", master, SlideLayout.TitleSlide);
        var to = _slides.Create("b", master, SlideLayout.TitleAndContent);
        var morph = new SlideMorph();

        var plan = morph.Plan(from, to);
        var title = to.Placeholder(PlaceholderRole.Title)!;
        var start = morph.Incoming(plan, title.Id, 0);
        var end = morph.Incoming(plan, title.Id, 1);

        Assert.NotNull(plan.To(title.Id));
        Assert.NotEqual(0, start.OffsetX + start.OffsetY);
        Assert.True(end.OffsetX == 0 && end.OffsetY == 0);
        Assert.Equal(0, morph.Outgoing(plan, "unmatched", 1).Opacity);
    }

    [Fact]
    public void EveryTransitionFamilyHasDistinctOoxmlForms()
    {
        var families = new TransitionFamilies().All.Where(family => family.Kind != TransitionKind.None).ToList();

        Assert.Equal(Enum.GetValues<TransitionKind>().Length - 1, families.Count);
        Assert.Equal(families.Count, families.Select(family => family.Kind).Distinct().Count());
        Assert.Equal(4, new TransitionCatalog().Find(TransitionKind.Split).Directions.Count);
    }
}
