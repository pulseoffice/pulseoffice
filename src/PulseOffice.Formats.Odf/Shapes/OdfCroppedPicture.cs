using System.Globalization;
using System.Text;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfCroppedPicture
{
    private readonly ImageHeader _header = new();

    public byte[]? Png(RasterImageObject image, DocumentSize size, VectorFallback renderer)
    {
        if (image.Crop == default) return null;
        var data = image.Data.ToArray();
        if (_header.Size(data) is not { Width: > 0, Height: > 0 } natural) return null;
        var (left, top, right, bottom) = image.Crop;
        var width = natural.Width * (1 - left - right);
        var height = natural.Height * (1 - top - bottom);
        if (width <= 0 || height <= 0) return null;
        var mediaType = _header.MediaType(data) ?? image.MediaType;
        var svg = string.Create(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\"><image x=\"{-left * natural.Width}\" y=\"{-top * natural.Height}\" width=\"{natural.Width}\" height=\"{natural.Height}\" preserveAspectRatio=\"none\" xlink:href=\"data:{mediaType};base64,{Convert.ToBase64String(data)}\"/></svg>");
        return renderer.Rendered(Encoding.UTF8.GetBytes(svg), size);
    }
}
