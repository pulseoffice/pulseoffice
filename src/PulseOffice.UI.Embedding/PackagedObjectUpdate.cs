using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;

namespace PulseOffice.UI.Embedding;

public sealed record PackagedUpdate(PackagedObject Content, DocumentSize Frame);

public interface IPackagedObjectUpdate
{
    PackagedUpdate? Update(PackagedObject packaged, DocumentSize frame, ReadOnlyMemory<byte> data);
}

public sealed class PackagedObjectUpdate(IEnumerable<IPackagedPreviewSource> sources) : IPackagedObjectUpdate
{
    private const double WholeContentTolerance = 1.25;

    private readonly IReadOnlyList<IPackagedPreviewSource> _sources = [.. sources];

    public PackagedUpdate? Update(PackagedObject packaged, DocumentSize frame, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(packaged);
        if (packaged.Data.Span.SequenceEqual(data.Span)) return null;
        var content = packaged with { Data = data };
        if (!packaged.HasReplacement || packaged.ShownAsIcon
            || _sources.FirstOrDefault(source => source.Reads(packaged.FileName)) is not { } source
            || source.Preview(packaged.FileName, data) is not { } after)
            return new PackagedUpdate(content, frame);

        if (source.Preview(packaged.FileName, packaged.Data) is { } before && ShowsWhole(frame, before.Size))
        {
            var resized = new DocumentSize(
                Scaled(frame.Width, after.Size.Width, before.Size.Width),
                Scaled(frame.Height, after.Size.Height, before.Size.Height));
            return new PackagedUpdate(content with { Replacement = after.Png, NaturalSize = after.Size }, resized);
        }

        return new PackagedUpdate(frame.IsEmpty ? content with { Replacement = after.Png } : content with { Replacement = Window(after, frame) }, frame);
    }

    private bool ShowsWhole(DocumentSize frame, DocumentSize natural)
    {
        if (frame.IsEmpty || natural.IsEmpty) return false;
        var horizontal = frame.Width.Value / (double)natural.Width.Value;
        var vertical = frame.Height.Value / (double)natural.Height.Value;
        return Math.Max(horizontal, vertical) / Math.Min(horizontal, vertical) <= WholeContentTolerance;
    }

    private Twip Scaled(Twip length, Twip after, Twip before) =>
        new((int)Math.Round(length.Value * (after.Value / (double)before.Value)));

    private byte[] Window(PackagedPicture picture, DocumentSize frame)
    {
        using var source = new MemoryStream(picture.Png);
        using var whole = new Bitmap(source);
        var scale = whole.Size.Width / picture.Size.Width.ToPoints();
        var pixels = new PixelSize(
            Math.Max(1, (int)Math.Ceiling(frame.Width.ToPoints() * scale)),
            Math.Max(1, (int)Math.Ceiling(frame.Height.ToPoints() * scale)));
        using var shown = new RenderTargetBitmap(pixels, new Vector(96, 96));
        using (var context = shown.CreateDrawingContext())
            context.DrawImage(whole, new Rect(whole.Size));
        using var stream = new MemoryStream();
        shown.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }
}
