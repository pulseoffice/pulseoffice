using System.Globalization;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Slicers;

public sealed record SlicerLook(
    IBrush Paper, IBrush Text, IBrush DimmedText, IBrush Border, IBrush Header, IBrush HeaderText,
    IBrush Selected, IBrush SelectedText, IBrush SelectedDimmed, IBrush SelectedDimmedText, IBrush SelectedBorder,
    IBrush Track, IBrush Thumb, IBrush Alert);

public interface ISlicerStyles
{
    IReadOnlyList<string> SlicerNames { get; }

    IReadOnlyList<string> TimelineNames { get; }

    SlicerLook Of(string styleName, SlicerInk ink);
}

public sealed class SlicerStyles(PulseOffice.UI.Theming.IColorContrast contrast, PulseOffice.Charts.IChartPalette palette) : ISlicerStyles
{
    public SlicerStyles() : this(new PulseOffice.UI.Theming.WcagColorContrast(), new PulseOffice.Charts.ChartPalette())
    {
    }

    private const int AccentCount = 6;
    private const double ReadableContrast = 4.5;
    private const double DimmedContrast = 3;
    private const int AlertAccent = 6;

    public IReadOnlyList<string> SlicerNames { get; } =
        [.. new[] { "SlicerStyleLight", "SlicerStyleDark" }.SelectMany(family => Enumerable.Range(1, AccentCount).Select(accent => family + accent.ToString(CultureInfo.InvariantCulture)))];

    public IReadOnlyList<string> TimelineNames { get; } =
        [.. new[] { "TimeSlicerStyleLight", "TimeSlicerStyleDark" }.SelectMany(family => Enumerable.Range(1, AccentCount).Select(accent => family + accent.ToString(CultureInfo.InvariantCulture)))];

    public SlicerLook Of(string styleName, SlicerInk ink)
    {
        ArgumentNullException.ThrowIfNull(styleName);
        ArgumentNullException.ThrowIfNull(ink);
        var paper = ColorOf(ink.Paper, Palette.Keys.Surface);
        var text = ColorOf(ink.Text, Palette.Keys.TextPrimary);
        var number = styleName.Length > 0 && char.IsAsciiDigit(styleName[^1]) ? Math.Clamp(styleName[^1] - '0', 1, AccentCount) : 1;
        var accent = Color.Parse(palette.For(number - 1));
        var strong = styleName.Contains("Dark", StringComparison.OrdinalIgnoreCase);

        var selected = Mix(accent, paper, strong ? 1 : 0.3);
        var selectedDimmed = Mix(accent, paper, strong ? 0.5 : 0.12);
        var header = strong ? selected : paper;
        return new SlicerLook(
            new SolidColorBrush(paper), new SolidColorBrush(text), Readable(Mix(text, paper, 0.55), paper, text, DimmedContrast),
            new SolidColorBrush(Mix(text, paper, 0.25)), new SolidColorBrush(header), new SolidColorBrush(Contrasting(header, text)),
            new SolidColorBrush(selected), new SolidColorBrush(Contrasting(selected, text)),
            new SolidColorBrush(selectedDimmed), Readable(Mix(Contrasting(selectedDimmed, text), selectedDimmed, 0.6), selectedDimmed, Contrasting(selectedDimmed, text), DimmedContrast),
            new SolidColorBrush(accent), new SolidColorBrush(Mix(text, paper, 0.1)), new SolidColorBrush(Mix(text, paper, 0.4)),
            new SolidColorBrush(strong ? Contrasting(header, text) : Color.Parse(palette.For(AlertAccent))));
    }

    private Color ColorOf(IBrush brush, string fallback) => brush is ISolidColorBrush solid ? solid.Color : Palette.Colors(dark: false)[fallback];

    private Color Mix(Color over, Color under, double share) => contrast.Over(under, over, share);

    private Color Contrasting(Color background, Color preferred)
    {
        if (contrast.Ratio(preferred, background) >= ReadableContrast) return preferred;
        var light = Color.Parse(Palette.OnAccent);
        var dark = Palette.Colors(dark: false)[Palette.Keys.TextPrimary];
        return contrast.Ratio(light, background) >= contrast.Ratio(dark, background) ? light : dark;
    }

    private SolidColorBrush Readable(Color wanted, Color background, Color fallback, double minimum) =>
        new(contrast.Ratio(wanted, background) >= minimum ? wanted : fallback);
}
