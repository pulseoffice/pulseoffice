using System.Globalization;
using System.Text;
using PulseOffice.Presentations;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

public sealed record PptxMediaPlayback(bool Loop, bool Muted, double Volume)
{
    public int StopAfterSlides { get; init; } = 1;

    public bool HideWhenStopped { get; init; }

    public bool RewindWhenFinished { get; init; }

    public bool FullScreen { get; init; }

    public static readonly PptxMediaPlayback Default = new(false, false, 1);
}

public sealed class PptxMediaTiming
{
    private const double FullVolume = 100000;
    private const double SchemaDefaultVolume = 50000;

    public string Nodes(Slide slide, IReadOnlyDictionary<string, uint> spidByElement, int firstId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var xml = new StringBuilder();
        var id = firstId;
        foreach (var media in slide.Elements.OfType<MediaElement>().Where(media => media.HasPlaybackSettings || IsCommanded(slide, media)))
        {
            if (!spidByElement.TryGetValue(media.Id, out var spid)) continue;
            var kind = media.Kind == MediaKind.Video ? "video" : "audio";
            var volume = (int)Math.Round(Math.Clamp(media.Volume, 0, 1) * FullVolume);
            xml.Append(CultureInfo.InvariantCulture,
                $"<p:{kind}{(media.PlaysFullScreen ? " fullScrn=\"1\"" : string.Empty)}><p:cMediaNode vol=\"{volume}\"{(media.Muted ? " mute=\"1\"" : string.Empty)}{(media.StopAfterSlides > 1 ? $" numSld=\"{Math.Min(media.StopAfterSlides, MediaElement.EverySlide)}\"" : string.Empty)}{(media.HideWhenStopped ? " showWhenStopped=\"0\"" : string.Empty)}>");
            xml.Append(CultureInfo.InvariantCulture,
                $"<p:cTn id=\"{id++}\"{(media.Loop ? " repeatCount=\"indefinite\"" : string.Empty)} fill=\"{(media.RewindWhenFinished ? "remove" : "hold")}\" display=\"0\">");
            xml.Append("<p:stCondLst><p:cond delay=\"indefinite\"/></p:stCondLst>");
            if (media.Kind == MediaKind.Audio)
                xml.Append("<p:endCondLst><p:cond evt=\"onStopAudio\" delay=\"0\"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:endCondLst>");
            xml.Append("</p:cTn>");
            xml.Append(CultureInfo.InvariantCulture, $"<p:tgtEl><p:spTgt spid=\"{spid}\"/></p:tgtEl></p:cMediaNode></p:{kind}>");
        }
        return xml.ToString();
    }

    public PptxMediaPlayback Read(P.Timing? timing, uint spid)
    {
        var node = timing?.Descendants<P.CommonMediaNode>()
            .FirstOrDefault(media => media.TargetElement?.ShapeTarget?.ShapeId?.Value == spid.ToString(CultureInfo.InvariantCulture));
        if (node is null) return PptxMediaPlayback.Default;
        return new PptxMediaPlayback(
            node.CommonTimeNode?.RepeatCount?.Value == "indefinite",
            node.Mute?.Value == true,
            (node.Volume?.Value ?? SchemaDefaultVolume) / FullVolume)
        {
            StopAfterSlides = (int)Math.Clamp(node.SlideCount?.Value ?? 1u, 1u, (uint)MediaElement.EverySlide),
            HideWhenStopped = node.ShowWhenStopped?.Value == false,
            RewindWhenFinished = node.CommonTimeNode?.Fill?.Value == P.TimeNodeFillValues.Remove,
            FullScreen = node.Parent is P.Video { FullScreen.Value: true },
        };
    }

    private bool IsCommanded(Slide slide, MediaElement media) =>
        slide.Animations.Any(effect => effect.Category == AnimationCategory.Media && string.Equals(effect.TargetId, media.Id, StringComparison.Ordinal));
}
