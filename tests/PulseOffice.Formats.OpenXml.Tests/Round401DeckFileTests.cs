using System.IO.Compression;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round401DeckFileTests
{
    private static readonly XNamespace Smil = "urn:oasis:names:tc:opendocument:xmlns:smil-compatible:1.0";
    private static readonly XNamespace Xml = XNamespace.Xml;
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    private Presentation Deck(SlideLayout layout = SlideLayout.TitleSlide)
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, layout));
        return deck;
    }

    private byte[] Odp(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private byte[] Pptx(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private XDocument Content(byte[] odp)
    {
        using var zip = new ZipArchive(new MemoryStream(odp));
        using var stream = zip.GetEntry("content.xml")!.Open();
        return XDocument.Load(stream);
    }

    [Fact]
    public void An_odp_trigger_names_a_dot_free_id_and_reads_back_to_the_model_ids()
    {
        var deck = Deck();
        var slide = deck.Slides[0];
        var title = slide.InZOrder().First();
        var subtitle = slide.InZOrder().Last();
        Assert.Contains('.', title.Id);
        slide.AddAnimation(new AnimationEffect { Id = slide.NextAnimationId(), TargetId = subtitle.Id, Preset = "fly-in", TriggerShapeId = title.Id });

        var bytes = Odp(deck);
        var content = Content(bytes);
        var begin = content.Descendants().Attributes(Smil + "begin").Select(attribute => attribute.Value).Single(value => value.EndsWith(".click", StringComparison.Ordinal));
        var target = begin[..^".click".Length];
        Assert.DoesNotContain('.', target);
        Assert.Contains(content.Descendants().Attributes(Xml + "id"), attribute => attribute.Value == target);
        Assert.DoesNotContain(content.Descendants().Attributes(Xml + "id"), attribute => attribute.Value.Contains('.', StringComparison.Ordinal));

        var read = new OdpReader(_themes, _masters).Read(new MemoryStream(bytes)).Value!;
        var effect = Assert.Single(read.Slides[0].Animations);
        Assert.Equal((title.Id, subtitle.Id), (effect.TriggerShapeId, effect.TargetId));
    }

    [Fact]
    public void A_browsed_sound_is_embedded_in_pptx_and_odp()
    {
        var deck = Deck(SlideLayout.Blank);
        var path = new SoundImport(new SoundTypes()).Import(deck, "beep.wav", [82, 73, 70, 70, 1, 2, 3, 4]);
        deck.Slides[0].Transition = new SlideTransition { Kind = TransitionKind.Fade, SoundPath = path };

        var pptx = new PptxReader(_themes, _masters).Read(new MemoryStream(Pptx(deck))).Value!;
        Assert.Equal(new byte[] { 82, 73, 70, 70, 1, 2, 3, 4 }, pptx.Sounds.Find(pptx.Slides[0].Transition.SoundPath)!.Data);

        var odp = new OdpReader(_themes, _masters).Read(new MemoryStream(Odp(deck))).Value!;
        Assert.Equal(new byte[] { 82, 73, 70, 70, 1, 2, 3, 4 }, odp.Sounds.Find(odp.Slides[0].Transition.SoundPath)!.Data);
    }

    [Fact]
    public void A_url_encoded_pptx_sound_name_is_decoded()
    {
        var deck = Deck(SlideLayout.Blank);
        deck.Sounds.Add(new EmbeddedSound("Media/x.wav", "audio/wav", [1, 2, 3]));
        deck.Slides[0].Transition = new SlideTransition { Kind = TransitionKind.Fade, SoundPath = "Media/x.wav" };
        using var buffer = new MemoryStream();
        buffer.Write(Pptx(deck));
        using (var document = PresentationDocument.Open(buffer, true))
            foreach (var sound in document.PresentationPart!.SlideParts.SelectMany(part => part.Slide!.Descendants<DocumentFormat.OpenXml.Presentation.Sound>()))
                sound.Name = "Cort%C3%A1zar.wav";

        var read = new PptxReader(_themes, _masters).Read(new MemoryStream(buffer.ToArray())).Value!;

        Assert.Equal("Media/Cortázar.wav", read.Slides[0].Transition.SoundPath);
    }

    [Fact]
    public void The_curve_path_and_the_three_dimensional_transitions_cross_odp_with_valid_ids()
    {
        var deck = Deck();
        deck.AddExisting(_slides.Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        var slide = deck.Slides[0];
        var target = slide.InZOrder().First().Id;
        slide.AddAnimation(new AnimationEffect { Id = slide.NextAnimationId(), TargetId = target, Category = AnimationCategory.MotionPath, Preset = "curve" });
        deck.Slides[1].Transition = new SlideTransition { Kind = TransitionKind.Flip, Direction = TransitionDirection.Left };

        var bytes = Odp(deck);
        var content = Content(bytes);

        Assert.Contains("ooo-motionpath-arc-right", content.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(content.Descendants().Attributes(Smil + "type"), attribute => attribute.Value is "turnAround" or "spinWipe");
        var read = new OdpReader(_themes, _masters).Read(new MemoryStream(bytes)).Value!;
        Assert.Equal((TransitionKind.Flip, TransitionDirection.Left), (read.Slides[1].Transition.Kind, read.Slides[1].Transition.Direction));
    }
}
