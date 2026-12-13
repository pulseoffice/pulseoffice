using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public interface IDeckImagePlacement
{
    ObjectElement? Element(Presentation deck, Slide slide, byte[] data, string name, string? linkPath = null, DocumentSize? shown = null);
}

public sealed class DeckImagePlacement(IRasterImageFiles images, IImageExtents extents) : IDeckImagePlacement
{
    public ObjectElement? Element(Presentation deck, Slide slide, byte[] data, string name, string? linkPath = null, DocumentSize? shown = null)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(data);
        var svg = linkPath is null && string.Equals(Path.GetExtension(name), ".svg", StringComparison.OrdinalIgnoreCase);
        if (images.PixelSize(data) is not var (pw, ph)) return null;

        var largest = new DocumentSize(new Twip(Math.Min(Twip.FromCentimeters(24).Value, deck.Size.Width.Value)), deck.Size.Height);
        var natural = extents.Natural(pw, ph > 0 && pw > 0 ? ph : (int)Math.Round(Math.Max(1, pw) * 0.66), new ImageBounds(largest, Twip.FromCentimeters(4)), shown);
        var (w, h) = (natural.Width, natural.Height);
        var x = new Twip((deck.Size.Width.Value - w.Value) / 2);
        var y = new Twip((deck.Size.Height.Value - h.Value) / 2);

        var id = Guid.NewGuid().ToString("N");
        PulseOffice.Document.Embedding.EmbeddedObject image = svg
            ? new VectorGraphicObject
            {
                Id = id,
                NaturalSize = new DocumentSize(w, h),
                Asset = new VectorAsset
                {
                    Id = id,
                    Name = Path.GetFileNameWithoutExtension(name),
                    SourceKind = VectorSourceKind.InlineSvg,
                    SvgContent = System.Text.Encoding.UTF8.GetString(data),
                },
            }
            : new RasterImageObject
            {
                Id = id,
                Data = data,
                MediaType = images.MediaTypeOf(name),
                LinkPath = linkPath,
                PixelWidth = pw,
                PixelHeight = ph,
                NaturalSize = new DocumentSize(w, h),
            };

        return new ObjectElement
        {
            Id = image.Id,
            Bounds = new DocumentRect(x, y, w, h),
            ZOrder = slide.Elements.Count,
            Content = image,
        };
    }
}
