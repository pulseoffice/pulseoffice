using Avalonia;
using Avalonia.Media.Imaging;
using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Units;

namespace PulseOffice.UI.Embedding;

public interface ISheetObjectFactory
{
    PackagedObject Create(string id, CellRangeContent grid, ExchangeRepresentation workbook);

    PackagedPicture? Picture(CellRangeContent grid);
}

public sealed class SheetObjectFactory(ICellGridConversions grids, IContentPainter painter) : ISheetObjectFactory
{
    private const double PixelsPerPoint = 2;
    private const double MaximumPixels = 4096;

    private readonly PulseOffice.Data.UI.TableRowFit _rows = new();

    public PackagedObject Create(string id, CellRangeContent grid, ExchangeRepresentation workbook)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(workbook);
        var table = Fitted(grids.Table(grid, id));
        var picture = Picture(table);
        return new PackagedObject
        {
            Id = id,
            Name = grid.SheetName,
            FileName = grid.SheetName + ".ods",
            MediaType = workbook.MediaType ?? ExchangeMediaTypes.Spreadsheet,
            Data = workbook.Data,
            NaturalSize = table.NaturalSize,
            Replacement = picture?.Png,
        };
    }

    public PackagedPicture? Picture(CellRangeContent grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return Picture(Fitted(grids.Table(grid, "preview")));
    }

    private DataTableObject Fitted(DataTableObject table)
    {
        var fitted = _rows.Fitted(table, table.NaturalSize.Width.ToPoints(), System.Globalization.CultureInfo.CurrentCulture);
        return fitted with { NaturalSize = table.NaturalSize with { Height = Twip.FromPoints(TableMetrics.TotalHeight(fitted)) } };
    }

    private PackagedPicture? Picture(DataTableObject table)
    {
        var width = table.NaturalSize.Width.ToPoints() * PixelsPerPoint;
        var height = table.NaturalSize.Height.ToPoints() * PixelsPerPoint;
        if (width < 1 || height < 1 || !painter.CanPaint(table)) return null;
        var scale = Math.Min(1, MaximumPixels / Math.Max(width, height));
        var pixels = new PixelSize((int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale));

        using var bitmap = new RenderTargetBitmap(pixels, new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Avalonia.Media.Brushes.White, new Rect(0, 0, pixels.Width, pixels.Height));
            painter.Paint(context, table, new Rect(0, 0, pixels.Width, pixels.Height), PixelsPerPoint * scale);
        }
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return new PackagedPicture(stream.ToArray(), table.NaturalSize);
    }
}
