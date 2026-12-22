using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round352PlaceholderIdentityTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(SlideLayout layout, Func<SlideMaster, SlideMaster>? shape = null)
    {
        var master = _masters.CreateStandard(_themes.Default);
        master = shape?.Invoke(master) ?? master;
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, layout));
        return deck;
    }

    private static MemoryStream Pptx(Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    private static IEnumerable<P.PlaceholderShape> Placeholders(OpenXmlPart part) =>
        part.RootElement!.Descendants<P.PlaceholderShape>();

    [Fact]
    public void Comparison_slide_placeholders_carry_distinct_indexes_that_match_their_layout()
    {
        using var buffer = Pptx(Deck(SlideLayout.Comparison));
        using var document = PresentationDocument.Open(buffer, false);
        var slide = document.PresentationPart!.SlideParts.Single();
        var onSlide = Placeholders(slide).Where(ph => ph.Type?.Value != P.PlaceholderValues.Title).Select(ph => ph.Index?.Value).ToList();
        var onLayout = Placeholders(slide.SlideLayoutPart!).Where(ph => ph.Type?.Value != P.PlaceholderValues.Title).Select(ph => ph.Index?.Value).ToList();

        Assert.Equal(4, onSlide.Count);
        Assert.Equal(onSlide.Count, onSlide.Distinct().Count());
        Assert.All(onSlide, index => Assert.Contains(index, onLayout));
    }

    [Fact]
    public void Layout_date_footer_and_number_keep_their_types_and_indexes()
    {
        var deck = Deck(SlideLayout.TitleSlide, master => master with
        {
            Layouts = [.. master.Layouts.Select(layout => layout.Kind != SlideLayout.TitleSlide ? layout : layout with
            {
                Placeholders =
                [
                    .. layout.Placeholders,
                    new PlaceholderTemplate(PlaceholderRole.Body, new DocumentRect(new Twip(100), new Twip(9000), new Twip(2000), new Twip(400)), new TextParagraph(string.Empty)) { Slot = new PlaceholderSlot("dt", 10, "half") },
                    new PlaceholderTemplate(PlaceholderRole.Body, new DocumentRect(new Twip(3000), new Twip(9000), new Twip(2000), new Twip(400)), new TextParagraph(string.Empty)) { Slot = new PlaceholderSlot("sldNum", 12, "quarter") },
                ],
            })],
        });
        deck.Slides[0].Replace(deck.Slides[0].Placeholder(PlaceholderRole.Title)! is var title ? title with { Text = title.Text with { Slot = new PlaceholderSlot("ctrTitle") } } : title);

        using var buffer = Pptx(deck);
        using (var document = PresentationDocument.Open(buffer, false))
        {
            var slide = document.PresentationPart!.SlideParts.Single();
            var layout = Placeholders(slide.SlideLayoutPart!).ToList();
            Assert.Contains(layout, ph => ph.Type?.Value == P.PlaceholderValues.DateAndTime && ph.Index?.Value == 10 && ph.Size?.Value == P.PlaceholderSizeValues.Half);
            Assert.Contains(layout, ph => ph.Type?.Value == P.PlaceholderValues.SlideNumber && ph.Index?.Value == 12);
            Assert.Contains(Placeholders(slide), ph => ph.Type?.Value == P.PlaceholderValues.CenteredTitle);
        }

        buffer.Position = 0;
        var read = new PptxReader(_themes, _masters).Read(buffer).Value!;
        Assert.Equal("ctrTitle", read.Slides[0].Placeholder(PlaceholderRole.Title)!.Text.Slot?.Kind);
        Assert.DoesNotContain(read.Slides[0].Elements.OfType<TextElement>(), element => element.Text.Slot?.IsChrome == true);
        Assert.Contains(read.Master.Template(SlideLayout.TitleSlide).Placeholders, placeholder => placeholder.Slot == new PlaceholderSlot("dt", 10, "half"));
    }

    [Fact]
    public void Only_layouts_read_from_the_file_or_used_by_slides_are_written()
    {
        var deck = Deck(SlideLayout.TitleSlide, master => master with
        {
            Layouts = [.. master.Layouts.Select(layout => layout with { Stock = layout.Kind != SlideLayout.TitleSlide && layout.Kind != SlideLayout.Blank })],
        });
        deck.AddExisting(_slides.Create(deck.NextId(), deck.Master, SlideLayout.TitleOnly));

        using var buffer = Pptx(deck);
        using var document = PresentationDocument.Open(buffer, false);

        Assert.Equal(3, document.PresentationPart!.SlideMasterParts.Single().SlideLayoutParts.Count());
    }

    [Fact]
    public void All_caps_and_upper_case_runs_cross_both_formats()
    {
        var deck = Deck(SlideLayout.Blank);
        deck.Slides[0].Add(new TextElement
        {
            Id = "caps",
            Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(4000), new Twip(1000)),
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Title") { Runs = [new TextRun("Title") { Case = TextCase.Upper }] }]),
        });

        using var buffer = Pptx(deck);
        var viaPptx = new PptxReader(_themes, _masters).Read(buffer).Value!;
        using var odp = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, odp).Succeeded);
        odp.Position = 0;
        var viaOdp = new OdpReader(_themes, _masters).Read(odp).Value!;

        foreach (var read in new[] { viaPptx, viaOdp })
            Assert.Contains(read.Slides[0].Elements.OfType<TextElement>().SelectMany(text => text.Text.Paragraphs).SelectMany(paragraph => paragraph.Runs), run => run.Case == TextCase.Upper);
    }

    [Fact]
    public void A_tinted_scheme_colour_in_a_layout_list_style_resolves_to_its_shade()
    {
        var deck = Deck(SlideLayout.TitleSlide);
        using var buffer = Pptx(deck);
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var layout = document.PresentationPart!.SlideParts.Single().SlideLayoutPart!;
            var subtitle = layout.SlideLayout!.Descendants<P.Shape>().First(shape => shape.Descendants<P.PlaceholderShape>().Any(ph => ph.Type?.Value == P.PlaceholderValues.SubTitle));
            var defaults = subtitle.TextBody!.ListStyle!.Descendants<DocumentFormat.OpenXml.Drawing.DefaultRunProperties>().First();
            defaults.RemoveAllChildren<DocumentFormat.OpenXml.Drawing.SolidFill>();
            defaults.PrependChild(new DocumentFormat.OpenXml.Drawing.SolidFill(new DocumentFormat.OpenXml.Drawing.SchemeColor(new DocumentFormat.OpenXml.Drawing.Tint { Val = 50000 }) { Val = DocumentFormat.OpenXml.Drawing.SchemeColorValues.Text1 }));
            defaults.Capital = DocumentFormat.OpenXml.Drawing.TextCapsValues.All;
            var slideSubtitle = document.PresentationPart.SlideParts.Single().Slide!.Descendants<P.Shape>().First(shape => shape.Descendants<P.PlaceholderShape>().Any(ph => ph.Type?.Value == P.PlaceholderValues.SubTitle));
            slideSubtitle.TextBody!.RemoveAllChildren<DocumentFormat.OpenXml.Drawing.Paragraph>();
            slideSubtitle.TextBody.Append(new DocumentFormat.OpenXml.Drawing.Paragraph(new DocumentFormat.OpenXml.Drawing.Run(new DocumentFormat.OpenXml.Drawing.Text("grey"))));
        }
        buffer.Position = 0;
        var read = new PptxReader(_themes, _masters).Read(buffer).Value!;
        var run = read.Slides[0].Placeholder(PlaceholderRole.Subtitle)!.Text.Paragraphs[0].Runs[0];

        Assert.Equal(TextCase.Upper, run.Case);
        Assert.NotNull(run.Color);
        Assert.NotEqual(read.Theme.Colors.Resolve(ColorRole.Text), run.Color);
    }
}
