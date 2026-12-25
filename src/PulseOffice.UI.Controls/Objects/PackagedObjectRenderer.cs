using PulseOffice.UI.Theming;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Runtime.CompilerServices;
using PulseOffice.Document.Embedding;

namespace PulseOffice.UI.Controls.Objects;

public sealed record PackagedPalette(IBrush Surface, IBrush Border, IBrush Text, IBrush Accent);

public interface IPackagedObjectRenderer
{
    void Render(DrawingContext context, PackagedObject packaged, Rect bounds, PackagedPalette palette);
}

public sealed class PackagedObjectRenderer : IPackagedObjectRenderer
{
    private const double LabelSize = 11;
    private const double LabelGap = 6;
    private const double IconGap = 4;
    private const double LeastLabelledHeight = 40;
    private const double LargestRadius = 28;
    private const double TwoLineHeight = 90;

    private readonly ConditionalWeakTable<PackagedObject, Bitmap?> _replacements = [];

    public void Render(
        DrawingContext context, PackagedObject packaged, Rect bounds, PackagedPalette palette)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(packaged);
        ArgumentNullException.ThrowIfNull(palette);

        if (Replacement(packaged) is { } picture)
        {
            context.DrawImage(picture, new Rect(picture.Size), bounds);
            return;
        }

        context.DrawRectangle(palette.Surface, new Pen(palette.Border), new RoundedRect(bounds, 6));

        var label = bounds.Height >= LeastLabelledHeight ? Label(packaged.FileName, bounds, palette.Text) : null;
        var area = bounds.Deflate(IconGap);
        if (label is not null) area = area.WithHeight(Math.Max(0, area.Height - label.Height - LabelGap));

        if (packaged.Packaged == PackagedObjectKind.Media) Play(context, area, palette);
        else Sheet(context, area, palette);

        if (label is not null) context.DrawText(label, new Point(bounds.X + LabelGap, bounds.Bottom - label.Height - LabelGap));
    }

    private static FormattedText Label(string name, Rect bounds, IBrush ink) => new(
        name, System.Globalization.CultureInfo.CurrentCulture, ReadingDirection.Of(name), Typeface.Default, LabelSize, ink)
    {
        MaxTextWidth = Math.Max(10, bounds.Width - 2 * LabelGap),
        MaxLineCount = bounds.Height < TwoLineHeight ? 1 : 2,
        Trimming = TextTrimming.CharacterEllipsis,
        TextAlignment = TextAlignment.Center,
    };

    private Bitmap? Replacement(PackagedObject packaged)
    {
        if (!packaged.HasReplacement) return null;
        return _replacements.GetValue(packaged, Decode);
    }

    private Bitmap? Decode(PackagedObject packaged)
    {
        try
        {
            using var stream = new MemoryStream(packaged.Replacement!.Value.ToArray());
            return new Bitmap(stream);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    private static void Play(DrawingContext context, Rect bounds, PackagedPalette palette)
    {
        var radius = Math.Min(Math.Min(bounds.Width, bounds.Height) * 0.5, LargestRadius);
        var centre = bounds.Center;

        context.DrawEllipse(palette.Accent, null, centre, radius, radius);

        var geometry = new StreamGeometry();

        using (var sink = geometry.Open())
        {
            sink.BeginFigure(new Point(centre.X - (radius * 0.3), centre.Y - (radius * 0.45)), true);
            sink.LineTo(new Point(centre.X + (radius * 0.5), centre.Y));
            sink.LineTo(new Point(centre.X - (radius * 0.3), centre.Y + (radius * 0.45)));
            sink.EndFigure(true);
        }

        context.DrawGeometry(Brushes.White, null, geometry);
    }

    private static void Sheet(DrawingContext context, Rect bounds, PackagedPalette palette)
    {
        var height = Math.Min(Math.Min(bounds.Height, bounds.Width), 2 * LargestRadius);
        var width = height / 1.3;

        var page = new Rect(
            bounds.Center.X - (width / 2),
            bounds.Center.Y - (height / 2),
            width,
            height);

        context.DrawRectangle(Brushes.White, new Pen(palette.Accent, 1.5), page, 2, 2);

        var fold = new StreamGeometry();

        using (var sink = fold.Open())
        {
            sink.BeginFigure(new Point(page.Right - (width * 0.32), page.Y), true);
            sink.LineTo(new Point(page.Right, page.Y + (height * 0.25)));
            sink.LineTo(new Point(page.Right - (width * 0.32), page.Y + (height * 0.25)));
            sink.EndFigure(true);
        }

        context.DrawGeometry(palette.Accent, null, fold);
    }
}
