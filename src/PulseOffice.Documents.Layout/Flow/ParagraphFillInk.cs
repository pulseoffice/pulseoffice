using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout.Flow;

public interface IParagraphFillInk
{
    TextParagraph Inked(TextParagraph effective);
}

public sealed class ParagraphFillInk(IShapeTextInk ink) : IParagraphFillInk
{
    private const string LightInk = "#FFFFFF";

    private const uint LightArgb = 0xFFFFFFFF;

    public TextParagraph Inked(TextParagraph effective)
    {
        ArgumentNullException.ThrowIfNull(effective);
        if (effective.Fill is not { IsVisible: true } fill) return effective;
        var style = ShapeStyle.Unfilled with { Fill = fill };
        if (!string.Equals(ink.Resolve(style, ShapeTextInk.PaperHex), LightInk, StringComparison.OrdinalIgnoreCase)) return effective;
        var runs = effective.Runs.Count == 0 ? [new TextRun(effective.Text)] : effective.Runs;
        return effective.WithRuns([.. runs.Select(run => run is { Color: null, ColorRole: null } ? run with { Color = LightArgb } : run)]);
    }
}
