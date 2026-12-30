using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Printing;

public sealed record PrintedSparkline(SparklinePoints Points, SparklineKind Kind, SparklineStyle Style);

public interface ISheetSparklines
{
    IEnumerable<CellAddress> Cells(Worksheet sheet);

    PrintedSparkline? At(Worksheet sheet, CellAddress address);
}

public sealed class SheetSparklines(ISparklineData data) : ISheetSparklines
{
    public SheetSparklines() : this(new SparklineData())
    {
    }

    public IEnumerable<CellAddress> Cells(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return sheet.Sparklines.Groups.SelectMany(group => group.Sparklines).Select(sparkline => sparkline.Cell);
    }

    public PrintedSparkline? At(Worksheet sheet, CellAddress address)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return sheet.Sparklines.At(address) is { } found
            ? new PrintedSparkline(data.Read(sheet, found.Group, found.Sparkline), found.Group.Kind, found.Group.Style)
            : null;
    }
}

public sealed class FrozenSheetSparklines(IReadOnlyDictionary<CellAddress, PrintedSparkline> sparklines) : ISheetSparklines
{
    public IEnumerable<CellAddress> Cells(Worksheet sheet) => sparklines.Keys;

    public PrintedSparkline? At(Worksheet sheet, CellAddress address) => sparklines.GetValueOrDefault(address);
}

public interface ISheetSparklinePainter
{
    void Paint(IPageCanvas canvas, PrintedSparkline sparkline, DocumentRect bounds);
}

public sealed class SheetSparklinePainter(ISparklineLayout layout) : ISheetSparklinePainter
{
    private const double TwipsPerPixel = 15;
    private const string FallbackHex = "#4682B4";

    public SheetSparklinePainter() : this(new SparklineLayout())
    {
    }

    public void Paint(IPageCanvas canvas, PrintedSparkline sparkline, DocumentRect bounds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(sparkline);
        var (width, height) = (bounds.Width.Value / TwipsPerPixel, bounds.Height.Value / TwipsPerPixel);
        foreach (var mark in layout.Marks(new SparklineArea(0, 0, width, height), sparkline.Points, sparkline.Kind, sparkline.Style))
        {
            var colour = Colour(mark.ColorHex);
            var outline = new OutlineBuilder();
            switch (mark)
            {
                case SparklineBlock { Area: var area }:
                    outline.Rectangle(area.X / width, area.Y / height, area.Width / width, area.Height / height);
                    canvas.DrawPath(new PrintPath(outline.Build(), bounds) { Fill = colour });
                    break;
                case SparklineDot dot:
                    outline.Ellipse(dot.Centre.X / width, dot.Centre.Y / height, dot.Radius / width, dot.Radius / height);
                    canvas.DrawPath(new PrintPath(outline.Build(), bounds) { Fill = colour });
                    break;
                case SparklineTrace trace when trace.Figures.Where(figure => figure.Count > 1).ToList() is { Count: > 0 } figures:
                    foreach (var figure in figures) outline.Polyline([.. figure.Select(point => (point.X / width, point.Y / height))]);
                    canvas.DrawPath(new PrintPath(outline.Build(), bounds)
                    {
                        Stroke = colour,
                        StrokeWidth = new Twip(Math.Max(1, (int)Math.Round(trace.Thickness * TwipsPerPixel))),
                    });
                    break;
            }
        }
    }

    private PrintColor Colour(string? hex) =>
        PrintColor.FromHex(hex?.TrimStart('#') is { Length: 6 or 8 } text && text.All(char.IsAsciiHexDigit) ? hex : FallbackHex);
}
