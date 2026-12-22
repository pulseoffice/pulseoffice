using System.IO.Compression;
using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round360TransitionTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(SlideTransition transition)
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        deck.Slides[0].Transition = transition;
        return deck;
    }

    private byte[] Pptx(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private string SlideXml(byte[] pptx)
    {
        using var zip = new ZipArchive(new MemoryStream(pptx));
        using var reader = new StreamReader(zip.GetEntry("ppt/slides/slide1.xml")!.Open());
        return reader.ReadToEnd();
    }

    private string Fallback(string xml) => xml[xml.IndexOf("Fallback", StringComparison.Ordinal)..];

    private Presentation ReadPptx(byte[] bytes) => new PptxReader(_themes, _masters).Read(new MemoryStream(bytes)).Value!;

    private Presentation RoundTripOdp(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        return new OdpReader(_themes, _masters).Read(new MemoryStream(buffer.ToArray())).Value!;
    }

    private SlideTransition PptxRoundTrip(SlideTransition transition) => ReadPptx(Pptx(Deck(transition))).Slides[0].Transition;

    [Theory]
    [InlineData(TransitionKind.Split, TransitionDirection.HorizontalIn)]
    [InlineData(TransitionKind.Split, TransitionDirection.VerticalOut)]
    [InlineData(TransitionKind.Zoom, TransitionDirection.Out)]
    [InlineData(TransitionKind.Reveal, TransitionDirection.Left)]
    [InlineData(TransitionKind.Vortex, TransitionDirection.Up)]
    [InlineData(TransitionKind.Curtains, TransitionDirection.Right)]
    [InlineData(TransitionKind.Ripple, TransitionDirection.LeftUp)]
    [InlineData(TransitionKind.Orbit, TransitionDirection.Down)]
    public void DirectionsSurviveBothFormats(TransitionKind kind, TransitionDirection direction)
    {
        var transition = new SlideTransition { Kind = kind, Direction = direction };

        var pptx = PptxRoundTrip(transition);
        var odp = RoundTripOdp(Deck(transition)).Slides[0].Transition;

        Assert.Equal((kind, direction), (pptx.Kind, pptx.Direction));
        Assert.Equal((kind, direction), (odp.Kind, odp.Direction));
    }

    [Fact]
    public void SplitWritesItsOrientationAndDirection() =>
        Assert.Contains("orient=\"horz\" dir=\"in\"", SlideXml(Pptx(Deck(new SlideTransition { Kind = TransitionKind.Split, Direction = TransitionDirection.HorizontalIn }))));

    [Fact]
    public void RevealIsThePowerPointRevealNotAFadeThroughBlack()
    {
        var xml = SlideXml(Pptx(Deck(new SlideTransition { Kind = TransitionKind.Reveal, Direction = TransitionDirection.Right })));

        Assert.Contains("p14:reveal", xml);
        Assert.DoesNotContain("thruBlk", xml);
    }

    [Fact]
    public void AFadeThroughBlackIsReadAsAFadeAndKeptWhole()
    {
        var native = "<p:fade xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" thruBlk=\"1\"/>";
        var read = PptxRoundTrip(new SlideTransition { Kind = TransitionKind.Fade, Native = new NativeTransition(NativeTransition.Ooxml, native, TransitionKind.Fade, TransitionDirection.None) });

        Assert.Equal(TransitionKind.Fade, read.Kind);
        Assert.Contains("thruBlk", read.CurrentNative!.Payload);
    }

    [Fact]
    public void AnUnknownVariantOfAFamilySurvives()
    {
        var native = "<p:wheel xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" spokes=\"3\"/>";
        var read = PptxRoundTrip(new SlideTransition { Kind = TransitionKind.Wheel, Native = new NativeTransition(NativeTransition.Ooxml, native, TransitionKind.Wheel, TransitionDirection.None) });

        Assert.Equal(TransitionKind.Wheel, read.Kind);
        Assert.Contains("spokes=\"3\"", read.CurrentNative!.Payload);
    }
}
