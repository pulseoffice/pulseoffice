using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;
using C = DocumentFormat.OpenXml.Drawing.Charts;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round344DeckFormatsTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(params SlideElement[] elements)
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
        foreach (var element in elements) slide.Add(element);
        deck.AddExisting(slide);
        return deck;
    }

    private static DocumentRect Box => new(new Twip(1000), new Twip(1000), new Twip(4000), new Twip(3000));

    private MemoryStream Pptx(Presentation deck)
    {
        var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return buffer;
    }

    private Presentation ThroughPptx(Presentation deck)
    {
        using var buffer = Pptx(deck);
        return new PptxReader(_themes, _masters).Read(buffer).Value!;
    }

    private Presentation ThroughOdp(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        return new OdpReader(_themes, _masters).Read(buffer).Value!;
    }

    private static TextElement Themed() => new()
    {
        Id = "t1",
        Bounds = Box,
        Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Ciao") { ColorRole = ColorRole.Text, Runs = [new TextRun("Ciao") { ColorRole = ColorRole.Text, FontSize = 24 }] }]),
    };

    [Fact]
    public void Theme_coloured_text_keeps_following_the_theme_through_pptx_and_odp()
    {
        foreach (var again in new[] { ThroughPptx(Deck(Themed())), ThroughOdp(Deck(Themed())) })
        {
            var run = again.Slides[0].Elements.OfType<TextElement>().Single().Text.Paragraphs[0].EffectiveRuns()[0];
            Assert.Null(run.Color);
            Assert.Equal(ColorRole.Text, run.ColorRole);
        }
    }

    [Fact]
    public void A_chart_with_its_own_data_carries_an_embedded_workbook_and_references()
    {
        var chart = new ObjectElement
        {
            Id = "c1",
            Bounds = Box,
            Content = new ChartDefinition
            {
                Id = "chart1",
                Type = ChartType.Column,
                SourceSheet = string.Empty,
                SourceRange = string.Empty,
                InlineData = new ChartData(["Nord", "Sud"], [new ChartSeries("Vendite", [120, 90])]),
            },
        };
        var deck = Deck(chart);

        using (var buffer = Pptx(deck))
        using (var package = PresentationDocument.Open(buffer, false))
        {
            var chartPart = package.PresentationPart!.SlideParts.Single().ChartParts.Single();
            Assert.NotNull(chartPart.ChartSpace!.GetFirstChild<C.ExternalData>());
            Assert.Single(chartPart.Parts, pair => pair.OpenXmlPart is EmbeddedPackagePart);
            Assert.NotEmpty(chartPart.ChartSpace.Descendants<C.NumberReference>());
            Assert.Empty(chartPart.ChartSpace.Descendants<C.NumberLiteral>());
        }

        var read = (ChartDefinition)ThroughPptx(deck).Slides[0].Elements.OfType<ObjectElement>().Single().Content;
        Assert.Equal(new[] { "Nord", "Sud" }, read.InlineData!.Categories);
        Assert.Equal(new[] { 120.0, 90.0 }, read.InlineData.Series[0].Values);
        Assert.Equal("Vendite", read.InlineData.Series[0].Name);
    }

    [Fact]
    public void A_video_without_a_poster_gets_a_visible_frame_and_reads_back_without_one()
    {
        var video = new MediaElement
        {
            Id = "v1",
            Bounds = Box,
            Kind = MediaKind.Video,
            Data = [0, 0, 0, 0x18, 0x66, 0x74, 0x79, 0x70, 0x6D, 0x70, 0x34, 0x32],
            MimeType = "video/mp4",
        };
        var deck = Deck(video);

        using (var buffer = Pptx(deck))
        using (var package = PresentationDocument.Open(buffer, false))
        {
            var image = package.PresentationPart!.SlideParts.Single().ImageParts.Single();
            using var stream = image.GetStream();
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            Assert.True(bytes.Length > 68);
        }

        Assert.Null(ThroughPptx(deck).Slides[0].Elements.OfType<MediaElement>().Single().PosterData);
    }
}
