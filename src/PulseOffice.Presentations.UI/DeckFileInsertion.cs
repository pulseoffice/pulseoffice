using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public interface IDeckFileInsertion
{
    Task InsertImageAsync(CancellationToken ct);

    Task InsertMediaAsync(CancellationToken ct);

    Task<MediaLook?> LookAsync(Presentation deck, string fileName, string mediaType, byte[] data);

    MediaElement PlaceMedia(DeckTarget target, Slide slide, string fileName, string mediaType, byte[] data, MediaLook? look = null);
}

public sealed class DeckFileInsertion(IActiveDeckContext context, IRasterImageFiles images, IPackagedFilePrompt files, IMediaFirstLook? looks = null) : IDeckFileInsertion
{
    public async Task InsertImageAsync(CancellationToken ct)
    {
        if (context.Target is not { } target || (target.CurrentSlide() is null && target.MasterSurface() is null)) return;
        if (await images.PickAsync(ct).ConfigureAwait(true) is not { } source) return;
        target.InsertImageBytes(source.Data, source.FileName);
    }

    public async Task InsertMediaAsync(CancellationToken ct)
    {
        if (context.Target is not { } target || target.CurrentSlide() is null) return;
        if (await files.PickAsync(PackagedObjectKind.Media, Guid.NewGuid().ToString("N"), ct).ConfigureAwait(true) is not { } media) return;
        var data = media.Data.ToArray();
        var look = await LookAsync(target.Deck, media.FileName, media.MediaType, data).ConfigureAwait(true);
        if (context.Target != target || target.CurrentSlide() is not { } slide) return;
        PlaceMedia(target, slide, media.FileName, media.MediaType, data, look);
    }

    public async Task<MediaLook?> LookAsync(Presentation deck, string fileName, string mediaType, byte[] data) =>
        looks is not null && mediaType.StartsWith("video", StringComparison.Ordinal)
            ? await looks.LookAsync(new MediaElement { Id = "probe", Kind = MediaKind.Video, Data = data, MimeType = mediaType, FileName = fileName }, deck).ConfigureAwait(true)
            : null;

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
            Bounds = Apart(slide, new DocumentRect(new Twip((target.Deck.Size.Width.Value - width.Value) / 2), new Twip((target.Deck.Size.Height.Value - height.Value) / 2), width, height), target.Deck.Size),
            ZOrder = slide.Elements.Count,
        };
        target.Actions.InsertMedia(slide, element);
        target.Select([element]);
        return element;
    }

    private DocumentRect Apart(Slide slide, DocumentRect centred, SlideSize size)
    {
        var placed = slide.Elements.OfType<MediaElement>().Select(media => media.Bounds).ToList();
        var step = Twip.FromCentimeters(1).Value;
        var candidate = centred;
        for (var attempt = 0; attempt < 12 && placed.Any(bounds => Overlap(bounds, candidate)); attempt++)
        {
            var corner = new DocumentRect(new Twip(size.Width.Value - centred.Width.Value - step / 2), new Twip(size.Height.Value - centred.Height.Value - step / 2), centred.Width, centred.Height);
            candidate = attempt == 0 ? corner : new DocumentRect(new Twip(Math.Max(0, candidate.Left.Value - step)), candidate.Top, centred.Width, centred.Height);
        }
        return candidate;
    }

    private bool Overlap(DocumentRect a, DocumentRect b) =>
        a.Left.Value < b.Left.Value + b.Width.Value && b.Left.Value < a.Left.Value + a.Width.Value
        && a.Top.Value < b.Top.Value + b.Height.Value && b.Top.Value < a.Top.Value + a.Height.Value;

    private (Twip Width, Twip Height) Frame(SlideSize slide, MediaLook? look)
    {
        var aspect = look is { Width: > 0, Height: > 0 } ? (double)look.Width / look.Height : 16.0 / 9;
        var width = (double)Twip.FromCentimeters(16).Value;
        var height = width / aspect;
        var fit = Math.Min(1, Math.Min(slide.Width.Value * 0.8 / width, slide.Height.Value * 0.8 / height));
        return (new Twip((int)Math.Round(width * fit)), new Twip((int)Math.Round(height * fit)));
    }
}
