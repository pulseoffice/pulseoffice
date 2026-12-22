using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IPicturePlaceholders
{
    bool IsPicturePlaceholder(SlideElement? element);

    TextElement? Target(Slide slide, SlideElement? selected);

    ObjectElement Fill(TextElement placeholder, ObjectElement picture);
}

public sealed class PicturePlaceholders : IPicturePlaceholders
{
    public bool IsPicturePlaceholder(SlideElement? element) => element is TextElement { Text.Role: PlaceholderRole.Picture };

    public TextElement? Target(Slide slide, SlideElement? selected)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (selected is not null && slide.Find(selected.Id) is TextElement chosen && IsPicturePlaceholder(chosen)) return chosen;
        return slide.Elements.OfType<TextElement>().Where(IsPicturePlaceholder).OrderBy(element => element.ZOrder).FirstOrDefault();
    }

    public ObjectElement Fill(TextElement placeholder, ObjectElement picture)
    {
        ArgumentNullException.ThrowIfNull(placeholder);
        ArgumentNullException.ThrowIfNull(picture);
        var box = placeholder.Bounds;
        var content = picture.Content is RasterImageObject raster ? Covering(raster, box) : picture.Content;
        return picture with { Bounds = box, ZOrder = placeholder.ZOrder, Content = content };
    }

    private RasterImageObject Covering(RasterImageObject raster, DocumentRect box)
    {
        if (raster.PixelWidth <= 0 || raster.PixelHeight <= 0 || box.Width.Value <= 0 || box.Height.Value <= 0) return raster;
        var picture = (double)raster.PixelWidth / raster.PixelHeight;
        var frame = (double)box.Width.Value / box.Height.Value;
        if (Math.Abs(picture - frame) < 1e-6) return raster;
        if (picture > frame)
        {
            var side = (1 - frame / picture) / 2;
            return raster with { Crop = (side, 0, side, 0), NaturalSize = new DocumentSize(box.Width, box.Height) };
        }
        var band = (1 - picture / frame) / 2;
        return raster with { Crop = (0, band, 0, band), NaturalSize = new DocumentSize(box.Width, box.Height) };
    }
}
