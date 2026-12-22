using PulseOffice.Exchange.Description;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckElementDescription
{
    Dictionary<string, object?> Describe(Slide slide, SlideElement element, int number);
}

public sealed class DeckElementDescription(IContentDescriber describer, IMediaStarts mediaStarts) : IDeckElementDescription
{
    public Dictionary<string, object?> Describe(Slide slide, SlideElement element, int number)
    {
        var description = new Dictionary<string, object?>
        {
            ["number"] = number,
            ["id"] = element.Id,
            ["xCm"] = describer.Centimeters(element.Bounds.Left),
            ["yCm"] = describer.Centimeters(element.Bounds.Top),
            ["widthCm"] = describer.Centimeters(element.Bounds.Width),
            ["heightCm"] = describer.Centimeters(element.Bounds.Height),
            ["rotationDegrees"] = element.RotationDegrees,
            ["hidden"] = element.Hidden,
            ["animations"] = slide.Animations.Count(effect => effect.TargetId == element.Id),
        };
        switch (element)
        {
            case TextElement text:
                description["type"] = "text";
                description["placeholder"] = text.Text.Role.ToString();
                description["text"] = text.Text.PlainText;
                description["paragraphs"] = describer.Rich(text.Text)["paragraphs"];
                break;
            case ObjectElement item:
                var content = describer.Object(item.Content);
                description["type"] = content["type"];
                description["content"] = content;
                if (content.TryGetValue("text", out var shown)) description["text"] = shown;
                break;
            case MediaElement media:
                description["type"] = "media";
                description["mediaKind"] = media.Kind.ToString();
                description["mimeType"] = media.MimeType;
                description["fileName"] = media.FileName;
                description["linkedPath"] = media.LinkedPath;
                description["loop"] = media.Loop;
                var start = mediaStarts.Of(slide.Animations, media.Id);
                description["autoPlay"] = start.IsAutomatic;
                description["start"] = start.Start.ToString();
                description["startDelayMs"] = start.DelayMs;
                description["stopAfterSlides"] = media.StopAfterSlides;
                description["hideWhenStopped"] = media.HideWhenStopped;
                description["rewind"] = media.RewindWhenFinished;
                description["fullScreen"] = media.FullScreen;
                description["muted"] = media.Muted;
                description["volume"] = media.Volume;
                description["trimStartMs"] = media.TrimStart.TotalMilliseconds;
                description["trimEndMs"] = media.TrimEnd.TotalMilliseconds;
                description["fadeInMs"] = media.FadeIn.TotalMilliseconds;
                description["fadeOutMs"] = media.FadeOut.TotalMilliseconds;
                break;
        }
        return description;
    }
}
