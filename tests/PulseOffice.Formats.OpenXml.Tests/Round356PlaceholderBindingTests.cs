using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using Xunit;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round356PlaceholderBindingTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private MemoryStream AppDeck()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        foreach (var layout in new[] { SlideLayout.TitleSlide, SlideLayout.TitleAndContent, SlideLayout.Comparison, SlideLayout.VerticalTitleAndText })
            deck.AddExisting(_slides.Create(deck.NextId(), master, layout));
        deck.HeaderFooter = new HeaderFooterSettings { ShowDate = true, ShowFooter = true, FooterText = "Ufficio", ShowSlideNumber = true, ShowOnTitleSlide = true };
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    private static string Kind(P.PlaceholderShape placeholder) => placeholder.Type?.InnerText ?? "obj";

    private static bool Binds(P.PlaceholderShape onSlide, P.PlaceholderShape onLayout) =>
        Kind(onSlide) is "title" or "ctrTitle"
            ? Kind(onLayout) == Kind(onSlide)
            : onLayout.Index?.Value == (onSlide.Index?.Value ?? 0) && (Kind(onLayout) == Kind(onSlide) || Kind(onSlide) is "obj" or "body");

    [Fact]
    public void Every_slide_placeholder_of_a_deck_made_in_the_app_binds_to_a_layout_placeholder()
    {
        using var buffer = AppDeck();
        using var document = PresentationDocument.Open(buffer, false);
        foreach (var slide in document.PresentationPart!.SlideParts)
        {
            var layout = slide.SlideLayoutPart!.RootElement!.Descendants<P.PlaceholderShape>().ToList();
            foreach (var placeholder in slide.Slide!.Descendants<P.PlaceholderShape>())
                Assert.True(layout.Any(candidate => Binds(placeholder, candidate)), $"{Kind(placeholder)} {placeholder.Index?.Value} on {slide.SlideLayoutPart.SlideLayout!.CommonSlideData!.Name}");
        }
    }

    [Fact]
    public void Title_slide_uses_ctrTitle_vertical_bodies_are_oriented_and_the_master_has_indented_text_styles()
    {
        using var buffer = AppDeck();
        using var document = PresentationDocument.Open(buffer, false);
        var layouts = document.PresentationPart!.SlideMasterParts.SelectMany(master => master.SlideLayoutParts).ToList();
        var title = layouts.Single(layout => layout.SlideLayout!.Type?.Value == P.SlideLayoutValues.Title);
        Assert.Contains(title.RootElement!.Descendants<P.PlaceholderShape>(), ph => ph.Type?.Value == P.PlaceholderValues.CenteredTitle);
        Assert.Contains(layouts.SelectMany(layout => layout.RootElement!.Descendants<P.PlaceholderShape>()), ph => ph.Orientation?.Value == P.DirectionValues.Vertical);

        var body = document.PresentationPart.SlideMasterParts.First().SlideMaster!.TextStyles!.BodyStyle!;
        var first = body.GetFirstChild<D.Level1ParagraphProperties>()!;
        var second = body.GetFirstChild<D.Level2ParagraphProperties>()!;
        Assert.True(second.LeftMargin!.Value > first.LeftMargin!.Value);
        Assert.Equal(PulseOffice.Foundation.Units.Emu.FromPoints(new OutlineLevelFormats().MarginPoints(1)).Value, (long)second.LeftMargin!.Value);
        Assert.Equal(PulseOffice.Foundation.Units.Emu.FromPoints(new OutlineLevelFormats().IndentPoints(1)).Value, (long)second.Indent!.Value);
        Assert.True(second.GetFirstChild<D.DefaultRunProperties>()!.FontSize!.Value < first.GetFirstChild<D.DefaultRunProperties>()!.FontSize!.Value);
        Assert.NotEqual(first.GetFirstChild<D.CharacterBullet>()!.Char!.Value, second.GetFirstChild<D.CharacterBullet>()!.Char!.Value);
    }

    [Fact]
    public void Master_footer_fields_use_the_theme_minor_font_at_twelve_points()
    {
        using var buffer = AppDeck();
        using var document = PresentationDocument.Open(buffer, false);
        var master = document.PresentationPart!.SlideMasterParts.First().SlideMaster!;
        var number = master.Descendants<P.Shape>().Single(shape => shape.Descendants<P.PlaceholderShape>().Any(ph => ph.Type?.Value == P.PlaceholderValues.SlideNumber));
        var defaults = number.TextBody!.ListStyle!.GetFirstChild<D.Level1ParagraphProperties>()!.GetFirstChild<D.DefaultRunProperties>()!;
        Assert.Equal(1200, defaults.FontSize!.Value);
        Assert.Equal("+mn-lt", defaults.GetFirstChild<D.LatinFont>()!.Typeface!.Value);
    }

    [Fact]
    public void A_deck_chart_without_own_colours_is_written_with_theme_accents_and_read_back_as_automatic()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        var chart = new PulseOffice.Charts.ChartDefinition
        {
            Id = "chart", Type = PulseOffice.Charts.ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty,
            InlineData = new PulseOffice.Charts.ChartData(["A", "B"], [new PulseOffice.Charts.ChartSeries("S", [1, 2])]),
        };
        slide.Add(new ObjectElement { Id = "o", Bounds = new PulseOffice.Foundation.Units.DocumentRect(new(0), new(0), new(4000), new(3000)), Content = chart });
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using (var document = PresentationDocument.Open(buffer, false))
        {
            var space = document.PresentationPart!.SlideParts.Single().ChartParts.Single().ChartSpace!;
            Assert.Contains(space.Descendants<D.SchemeColor>(), colour => colour.Val?.Value == D.SchemeColorValues.Accent1);
        }

        buffer.Position = 0;
        var read = new PptxReader(_themes, _masters).Read(buffer).Value!;
        var back = read.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<PulseOffice.Charts.ChartDefinition>().Single();
        Assert.Null(back.ExplicitSeriesColor(0));
    }

    [Fact]
    public void A_slide_without_its_number_keeps_that_choice_in_pptx()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        deck.AddExisting(_slides.Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        deck.HeaderFooter = new HeaderFooterSettings { ShowFooter = true, FooterText = "Ufficio", ShowSlideNumber = true, ShowOnTitleSlide = true };
        deck.Slides[1].HeaderFooter = new HeaderFooterSettings { ShowFooter = true, FooterText = "Ufficio", ShowOnTitleSlide = true };
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var read = new PptxReader(_themes, _masters).Read(buffer).Value!;

        Assert.Null(read.Slides[0].HeaderFooter);
        Assert.False(read.Slides[1].HeaderFooter!.ShowSlideNumber);
    }
}
