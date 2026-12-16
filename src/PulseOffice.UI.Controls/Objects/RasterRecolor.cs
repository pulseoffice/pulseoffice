using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Objects;

public sealed record RecolorResult(RasterImageObject Image, int Replaced);

public interface IRasterRecolor
{
    RecolorResult? Apply(RasterImageObject raster, IReadOnlyList<ColorReplacementRule> rules);
}

public sealed class RasterRecolor(IBitmapPixels pixels) : IRasterRecolor
{
    public RecolorResult? Apply(RasterImageObject raster, IReadOnlyList<ColorReplacementRule> rules)
    {
        ArgumentNullException.ThrowIfNull(raster);
        if (pixels.Decode(raster.Data.ToArray()) is not { } bitmap) return null;

        var filter = new ColorReplacementFilter(rules);
        var edited = pixels.Edit(bitmap, filter.Apply);
        if (filter.Replaced == 0) return new RecolorResult(raster, 0);

        return new RecolorResult(raster with { Data = pixels.EncodePng(edited), MediaType = "image/png" }, filter.Replaced);
    }
}
