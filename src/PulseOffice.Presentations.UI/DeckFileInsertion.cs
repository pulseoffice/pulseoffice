using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public interface IDeckFileInsertion
{
    Task InsertImageAsync(CancellationToken ct);

    Task InsertMediaAsync(CancellationToken ct);

    MediaElement PlaceMedia(DeckTarget target, Slide slide, string fileName, string mediaType, byte[] data, MediaLook? look = null);
}

public sealed class DeckFileInsertion(IActiveDeckContext context, IRasterImageFiles images, IPackagedFilePrompt files, IMediaFirstLook? looks = null) : IDeckFileInsertion
{
    public async Task InsertImageAsync(CancellationToken ct)
    {
        if (context.Target is not { } target || target.CurrentSlide() is null) return;
        if (await images.PickAsync(ct).ConfigureAwait(true) is not { } source) return;
        target.InsertImageBytes(source.Data, source.FileName);
    }

    public async Task InsertMediaAsync(CancellationToken ct)
    {
        if (context.Target is not { } target || target.CurrentSlide() is null) return;
        if (await files.PickAsync(PackagedObjectKind.Media, Guid.NewGuid().ToString("N"), ct).ConfigureAwait(true) is not { } media) return;
        var data = media.Data.ToArray();
        var look = looks is not null && media.MediaType.StartsWith("video", StringComparison.Ordinal)
            ? await looks.LookAsync(new MediaElement { Id = "probe", Kind = MediaKind.Video, Data = data, MimeType = media.MediaType, FileName = media.FileName }, target.Deck).ConfigureAwait(true)
            : null;
        if (context.Target != target || target.CurrentSlide() is not { } slide) return;
        PlaceMedia(target, slide, media.FileName, media.MediaType, data, look);
    }

    public MediaElement PlaceMedia(DeckTarget target, Slide slide, string fileName, string mediaType, byte[] data, MediaLook? look = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(slide);
        var video = mediaType.StartsWith("video", StringComparison.Ordinal);
        var (width, height) = video ? Frame(target.Deck.Size, look) : (Twip.FromCentimeters(4), Twip.FromCentimeters(4));
        var element = new MediaElement
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = video ? MediaKind.Video : MediaKind.Audio,
            Data = data,
            MimeType = mediaType,
            FileName = fileName,
            PosterData = look?.Poster,
            Bounds = new DocumentRect(new Twip((target.Deck.Size.Width.Value - width.Value) / 2), new Twip((target.Deck.Size.Height.Value - height.Value) / 2), width, height),
            ZOrder = slide.Elements.Count,
        };
        target.Actions.InsertMedia(slide, element);
        target.Select([element]);
        return element;
    }

    private (Twip Width, Twip Height) Frame(SlideSize slide, MediaLook? look)
    {
        var aspect = look is { Width: > 0, Height: > 0 } ? (double)look.Width / look.Height : 16.0 / 9;
        var width = (double)Twip.FromCentimeters(16).Value;
        var height = width / aspect;
        var fit = Math.Min(1, Math.Min(slide.Width.Value * 0.8 / width, slide.Height.Value * 0.8 / height));
        return (new Twip((int)Math.Round(width * fit)), new Twip((int)Math.Round(height * fit)));
    }
}
