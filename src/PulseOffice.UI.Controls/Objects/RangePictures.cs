using System.Globalization;
using System.Text;
using System.Xml;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Units;

namespace PulseOffice.UI.Controls.Objects;

public interface IRangePictures
{
    ExchangeRepresentation? Take(ExchangePackage package);

    EmbeddedObject? Create(string id, ExchangeRepresentation picture, SheetRangeLink link);

    EmbeddedObject? Refreshed(EmbeddedObject current, RangeLinkReading reading);

    DocumentSize Shown(DocumentSize shown, EmbeddedObject before, EmbeddedObject after);
}

public sealed class RangePictures(IRasterImageFiles files, PulseOffice.UI.Controls.Exchange.IExchangePictures taken) : IRangePictures
{
    private const string PngMediaType = "image/png";
    private const double PixelsPerPoint = 2;

    public ExchangeRepresentation? Take(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Find(ExchangeFlavor.Svg) is { Data.IsEmpty: false } vector ? vector : taken.Take(package);
    }

    public EmbeddedObject? Create(string id, ExchangeRepresentation picture, SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(link);
        var name = $"{link.Sheet}!{link.Range}";
        if (picture.Flavor == ExchangeFlavor.Svg)
        {
            var svg = picture.AsText();
            return new VectorGraphicObject
            {
                Id = id,
                Asset = new VectorAsset { Id = id, Name = name, SourceKind = VectorSourceKind.InlineSvg, SvgContent = svg },
                NaturalSize = picture.Size ?? Measured(svg) ?? default,
                RangeLink = link,
            };
        }
        var data = picture.Data.ToArray();
        if (files.PixelSize(data) is not var (width, height)) return null;
        return new RasterImageObject
        {
            Id = id,
            Data = data,
            MediaType = PngMediaType,
            PixelWidth = width,
            PixelHeight = height,
            NaturalSize = picture.Size ?? new DocumentSize(Twip.FromPoints(width / PixelsPerPoint), Twip.FromPoints(height / PixelsPerPoint)),
            RangeLink = link,
        };
    }

    public EmbeddedObject? Refreshed(EmbeddedObject current, RangeLinkReading reading)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(reading);
        if (reading.Picture is not { } picture || Create(current.Id, picture, reading.Link) is not { } fresh) return null;
        return (current, fresh) switch
        {
            (VectorGraphicObject old, VectorGraphicObject drawn) => old with { Asset = drawn.Asset with { Id = old.Asset.Id }, NaturalSize = drawn.NaturalSize, RangeLink = drawn.RangeLink },
            (RasterImageObject old, RasterImageObject drawn) => old with
            {
                Data = drawn.Data,
                MediaType = drawn.MediaType,
                PixelWidth = drawn.PixelWidth,
                PixelHeight = drawn.PixelHeight,
                NaturalSize = drawn.NaturalSize,
                RangeLink = drawn.RangeLink,
            },
            _ => fresh with { Name = current.Name, Title = current.Title, Description = current.Description, AspectLock = current.AspectLock },
        };
    }

    public DocumentSize Shown(DocumentSize shown, EmbeddedObject before, EmbeddedObject after)
    {
        if (Extent(before) is not { IsEmpty: false } old || Extent(after) is not { IsEmpty: false } fresh || old == fresh) return shown;
        return new DocumentSize(Scaled(shown.Width, old.Width, fresh.Width), Scaled(shown.Height, old.Height, fresh.Height));
    }

    private Twip Scaled(Twip shown, Twip before, Twip after) => new(Math.Max(1, (int)Math.Round((double)shown.Value * after.Value / before.Value)));

    private DocumentSize? Extent(EmbeddedObject content) => content switch
    {
        VectorGraphicObject { Asset.SvgContent: { } svg } => Measured(svg),
        RasterImageObject { PixelWidth: > 0, PixelHeight: > 0 } raster => new DocumentSize(Twip.FromPoints(raster.PixelWidth / PixelsPerPoint), Twip.FromPoints(raster.PixelHeight / PixelsPerPoint)),
        RasterImageObject { Data.Length: > 0 } raster when files.PixelSize(raster.Data.ToArray()) is var (width, height) =>
            new DocumentSize(Twip.FromPoints(width / PixelsPerPoint), Twip.FromPoints(height / PixelsPerPoint)),
        _ => null,
    };

    private DocumentSize? Measured(string svg)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(svg), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            reader.MoveToContent();
            return Points(reader.GetAttribute("width")) is { } width && Points(reader.GetAttribute("height")) is { } height
                ? new DocumentSize(Twip.FromPoints(width), Twip.FromPoints(height))
                : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private double? Points(string? length) =>
        length is not null && length.EndsWith("pt", StringComparison.Ordinal)
        && double.TryParse(length.AsSpan(0, length.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value is > 0 and < 100_000 ? value : null;
}
