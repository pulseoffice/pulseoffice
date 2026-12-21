using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class MediaStartFormatTests
{
    private const string PNs = "http://schemas.openxmlformats.org/presentationml/2006/main";

    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();
    private readonly IMediaStarts _starts = new MediaStarts();

    private Presentation Deck(MediaStartChoice choice, Func<MediaElement, MediaElement>? change = null, MediaKind kind = MediaKind.Audio)
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(_slides.Create(deck.NextId(), master, SlideLayout.Blank));
        var media = new MediaElement
        {
            Id = "song",
            Bounds = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(3), Twip.FromCentimeters(3)),
            Kind = kind,
            Data = kind == MediaKind.Audio ? [1, 2, 3] : [0, 0, 0, 24, 102, 116, 121, 112],
            MimeType = kind == MediaKind.Audio ? "audio/mpeg" : "video/mp4",
        };
        var slide = deck.Slides[0];
        slide.Add(change?.Invoke(media) ?? media);
        slide.AddAnimation(new AnimationEffect { Id = "fade", TargetId = "song", Preset = "fade" });
        var effects = _starts.With(slide, "song", choice, 5312);
        slide.RemoveAnimation("fade");
        foreach (var effect in effects) slide.AddAnimation(effect);
        return deck;
    }

    private byte[] Pptx(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private byte[] Odp(Presentation deck)
    {
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        return buffer.ToArray();
    }

    private Presentation FromPptx(byte[] bytes) => new PptxReader(_themes, _masters).Read(new MemoryStream(bytes)).Value!;

    private Presentation FromOdp(byte[] bytes) => new OdpReader(_themes, _masters).Read(new MemoryStream(bytes)).Value!;

    private string Part(byte[] bytes, string name)
    {
        using var archive = new ZipArchive(new MemoryStream(bytes));
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }

    private MediaElement Song(Presentation deck) => deck.Slides[0].Elements.OfType<MediaElement>().Single();

    [Theory]
    [InlineData(MediaStart.WhenClicked, 0)]
    [InlineData(MediaStart.WhenClicked, 700)]
    [InlineData(MediaStart.InClickSequence, 0)]
    [InlineData(MediaStart.WithPrevious, 1500)]
    [InlineData(MediaStart.AfterPrevious, 250)]
    public void Every_start_choice_crosses_both_formats(MediaStart start, int delay)
    {
        var choice = new MediaStartChoice(start, delay);
        var back = FromPptx(Pptx(FromOdp(Odp(FromPptx(Pptx(Deck(choice)))))));

        Assert.Equal(choice, _starts.Of(back.Slides[0].Animations, Song(back).Id));
        if (choice != default) Assert.Equal(5312, _starts.EffectOf(back.Slides[0].Animations, Song(back).Id)!.DurationMs);
        Assert.Contains(back.Slides[0].Animations, effect => effect.Category == AnimationCategory.Entrance);
    }

    [Fact]
    public void The_playback_settings_cross_both_formats()
    {
        MediaElement Change(MediaElement media) => media with { StopAfterSlides = 999, HideWhenStopped = true, RewindWhenFinished = true, FullScreen = true, Loop = true };
        var back = Song(FromPptx(Pptx(FromOdp(Odp(Deck(default, Change, MediaKind.Video))))));

        Assert.Equal((999, true, true, true, true), (back.StopAfterSlides, back.HideWhenStopped, back.RewindWhenFinished, back.FullScreen, back.Loop));
    }

    [Fact]
    public void Pptx_writes_the_play_command_and_the_media_node_as_powerpoint_does()
    {
        var xml = XElement.Parse(Part(Pptx(Deck(new MediaStartChoice(MediaStart.AfterPrevious), media => media with { StopAfterSlides = 999, HideWhenStopped = true })), "ppt/slides/slide1.xml"));
        XNamespace p = PNs;
        var play = Assert.Single(xml.Descendants(p + "cTn"), node => (string?)node.Attribute("presetClass") == "mediacall");
        Assert.Equal(("1", "afterEffect"), ((string?)play.Attribute("presetID"), (string?)play.Attribute("nodeType")));
        var command = Assert.Single(play.Descendants(p + "cmd"));
        Assert.Equal(("call", "playFrom(0.0)"), ((string?)command.Attribute("type"), (string?)command.Attribute("cmd")));
        Assert.Equal("5312", (string?)command.Descendants(p + "cTn").Single().Attribute("dur"));
        var node = Assert.Single(xml.Descendants(p + "cMediaNode"));
        Assert.Equal(p + "audio", node.Parent!.Name);
        Assert.Equal(("999", "0"), ((string?)node.Attribute("numSld"), (string?)node.Attribute("showWhenStopped")));
        Assert.Equal("onStopAudio", (string?)node.Descendants(p + "endCondLst").Single().Element(p + "cond")!.Attribute("evt"));
    }

    [Fact]
    public void Odp_writes_the_media_command_as_the_reference_suite_does()
    {
        var content = Part(Odp(Deck(new MediaStartChoice(MediaStart.WithPrevious))), "content.xml");

        Assert.Contains("presentation:preset-id=\"ooo-media-start\"", content);
        Assert.Contains("presentation:preset-class=\"media-call\"", content);
        Assert.Contains("anim:command=\"play\"", content);
    }

    [Fact]
    public void A_powerpoint_timing_with_play_toggle_and_stop_is_read()
    {
        string Effect(int id, int preset, string node, string command, int delay) =>
            $"""<p:par><p:cTn id="{id}" presetID="{preset}" presetClass="mediacall" presetSubtype="0" fill="hold" nodeType="{node}"><p:stCondLst><p:cond delay="{delay}"/></p:stCondLst><p:childTnLst><p:cmd type="call" cmd="{command}"><p:cBhvr><p:cTn id="{id + 1}" dur="{(preset == 1 ? 5312 : 1)}" fill="hold"/><p:tgtEl><p:spTgt spid="4"/></p:tgtEl></p:cBhvr></p:cmd></p:childTnLst></p:cTn></p:par>""";
        var timing = new P.Timing($"""
            <p:timing xmlns:p="{PNs}"><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst>
            <p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst>
            <p:par><p:cTn id="3" fill="hold"><p:stCondLst><p:cond delay="indefinite"/><p:cond evt="onBegin" delay="0"><p:tn val="2"/></p:cond></p:stCondLst><p:childTnLst><p:par><p:cTn id="4" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>{Effect(5, 1, "afterEffect", "playFrom(0.0)", 750)}</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par>
            <p:par><p:cTn id="7" fill="hold"><p:stCondLst><p:cond delay="indefinite"/></p:stCondLst><p:childTnLst><p:par><p:cTn id="8" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>{Effect(9, 3, "clickEffect", "stop", 0)}</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par>
            </p:childTnLst></p:cTn></p:seq>
            <p:video fullScrn="1"><p:cMediaNode vol="80000" numSld="3" showWhenStopped="0"><p:cTn id="11" fill="remove" display="0"><p:stCondLst><p:cond delay="indefinite"/></p:stCondLst></p:cTn><p:tgtEl><p:spTgt spid="4"/></p:tgtEl></p:cMediaNode></p:video>
            <p:seq concurrent="1" nextAc="seek"><p:cTn id="12" restart="whenNotActive" fill="hold" evtFilter="cancelBubble" nodeType="interactiveSeq"><p:stCondLst><p:cond evt="onClick" delay="0"><p:tgtEl><p:spTgt spid="4"/></p:tgtEl></p:cond></p:stCondLst><p:childTnLst><p:par><p:cTn id="13" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>{Effect(15, 2, "clickEffect", "togglePause", 0)}</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:seq>
            </p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>
            """);

        var effects = new PptxAnimationMapper().FromTiming(timing, spid => spid == 4 ? ["film"] : [], "s");
        var settings = new PptxMediaTiming().Read(timing, 4);

        Assert.Equal([MediaPresets.Play, MediaPresets.Stop, MediaPresets.TogglePause], effects.Select(effect => effect.Preset));
        Assert.Equal(new MediaStartChoice(MediaStart.AfterPrevious, 750), _starts.Of(effects, "film"));
        Assert.Equal("film", effects[2].TriggerShapeId);
        Assert.Equal((3, true, true, true), (settings.StopAfterSlides, settings.HideWhenStopped, settings.RewindWhenFinished, settings.FullScreen));
    }

    [Theory]
    [InlineData("play", MediaPresets.Play)]
    [InlineData("togglePause", MediaPresets.TogglePause)]
    [InlineData("toggle-pause", MediaPresets.TogglePause)]
    [InlineData("stop", MediaPresets.Stop)]
    public void The_command_names_the_effect_when_the_preset_number_does_not(string command, string preset)
    {
        var timing = new P.Timing($"""<p:timing xmlns:p="{PNs}"><p:tnLst><p:par><p:cTn id="1" presetID="0" presetClass="mediacall" fill="hold" nodeType="withEffect"><p:childTnLst><p:cmd type="call" cmd="{command}"><p:cBhvr><p:cTn id="2" dur="1" fill="hold"/><p:tgtEl><p:spTgt spid="4"/></p:tgtEl></p:cBhvr></p:cmd></p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>""");

        Assert.Equal(preset, Assert.Single(new PptxAnimationMapper().FromTiming(timing, _ => ["film"], "s")).Preset);
    }

    [Fact]
    public void A_reference_suite_media_effect_is_read_from_odp()
    {
        var bytes = Odp(Deck(new MediaStartChoice(MediaStart.InClickSequence)));
        using var buffer = new MemoryStream();
        buffer.Write(bytes);
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("content.xml")!;
            XDocument content;
            using (var source = entry.Open()) content = XDocument.Load(source);
            XNamespace anim = "urn:oasis:names:tc:opendocument:xmlns:animation:1.0";
            XNamespace smil = "urn:oasis:names:tc:opendocument:xmlns:smil-compatible:1.0";
            XNamespace pres = "urn:oasis:names:tc:opendocument:xmlns:presentation:1.0";
            var play = content.Descendants(anim + "par").Single(par => (string?)par.Attribute(pres + "preset-class") == "media-call");
            var target = (string?)play.Descendants().Attributes(smil + "targetElement").First();
            play.ReplaceWith(new XElement(anim + "par",
                new XAttribute(smil + "begin", "0.5s"), new XAttribute(smil + "fill", "hold"),
                new XAttribute(pres + "node-type", "after-previous"), new XAttribute(pres + "preset-class", "media-call"), new XAttribute(pres + "preset-id", "ooo-media-toggle-pause"),
                new XElement(anim + "command", new XAttribute(smil + "begin", "0s"), new XAttribute(smil + "dur", "0.001s"), new XAttribute(smil + "fill", "hold"),
                    new XAttribute(smil + "targetElement", target!), new XAttribute(anim + "command", "toggle-pause"))));
            entry.Delete();
            using var written = new StreamWriter(archive.CreateEntry("content.xml").Open(), new UTF8Encoding(false));
            written.Write(content.ToString(SaveOptions.DisableFormatting));
        }

        var effect = Assert.Single(FromOdp(buffer.ToArray()).Slides[0].Animations, effect => effect.Category == AnimationCategory.Media);

        Assert.Equal((MediaPresets.TogglePause, AnimationTrigger.AfterPrevious, 500), (effect.Preset, effect.Trigger, effect.DelayMs));
    }
}
