using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public sealed record ChartInk(IBrush Text, IBrush Paper)
{
    public static readonly ChartInk Print = new(Brushes.Black, Brushes.White);

    public PulseOffice.Charts.IChartPalette? Palette { get; init; }

    public IBrush Muted => Faded(Text, 0.5, Brushes.Gray);

    public IBrush Stroke => Faded(Text, 0.55, Brushes.Gray);

    public IBrush Grid => Faded(Text, 0.2, new SolidColorBrush(Colors.Gray, 0.3));

    public IBrush Strong => Text;

    public IBrush Separator => Paper;

    public IBrush Track => Faded(Text, 0.15, new SolidColorBrush(Colors.Gray, 0.25));

    private static IBrush Faded(IBrush brush, double opacity, IBrush fallback) =>
        brush is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, opacity * solid.Opacity) : fallback;

    public const double MarkContrast = 3.0;

    public static ChartInk Over(Color paper, IColorContrast contrast)
    {
        ArgumentNullException.ThrowIfNull(contrast);
        var dark = ((ISolidColorBrush)Print.Text).Color;
        var light = ((ISolidColorBrush)Print.Paper).Color;
        return contrast.Ratio(dark, paper) >= contrast.Ratio(light, paper) ? Print : new ChartInk(Print.Paper, new SolidColorBrush(paper));
    }

    public Color Mark(Color colour) =>
        ReferenceEquals(this, Print) || Paper is not ISolidColorBrush paper
            ? colour
            : new WcagColorContrast().Readable(colour, [paper.Color], MarkContrast);

    public IBrush Backdrop => Paper is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, 0.7 * solid.Opacity) : new SolidColorBrush(Colors.White, 0.7);
}

public sealed class ChartText(CultureInfo culture, ChartInk? ink = null, IChartNumberFormats? formats = null)
{
    public CultureInfo Culture => culture;

    public ChartInk Ink { get; } = ink ?? ChartInk.Print;

    private readonly IChartNumberFormats _formats = formats ?? new ChartNumberFormats();

    public FormattedText Layout(string text, IBrush brush, double size, bool bold = false) =>
        new(text, culture, ReadingDirection.Of(text),
            new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal),
            size, brush);

    public string Number(double value) => Number(value, Math.Abs(value) >= 1000 ? "#,##0" : "0.##");

    public string Number(double value, string pattern) =>
        double.IsFinite(value) ? value.ToString(pattern, culture) : string.Empty;

    public string Formatted(double value, string? code)
    {
        if (code is not { Length: > 0 } || code.Equals("General", StringComparison.OrdinalIgnoreCase)) return Number(value);
        try
        {
            return _formats.Format(value, code, culture);
        }
        catch (FormatException)
        {
            return Number(value);
        }
    }

    public void Centred(DrawingContext context, FormattedText text, Point centre) =>
        context.DrawText(text, new Point(centre.X - text.Width / 2, centre.Y - text.Height / 2));
}
