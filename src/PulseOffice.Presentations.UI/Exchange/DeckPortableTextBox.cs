using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Colors;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Exchange;

public interface IDeckPortableTextBox
{
    ShapeObject? Portable(TextElement element, ITextTheme theme);
}

public sealed class DeckPortableTextBox(IShapeRichText richText) : IDeckPortableTextBox
{
    public ShapeObject? Portable(TextElement element, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        if (element.Text.IsEmpty) return null;
        var resolved = new RichText(element.Text.Role, [.. element.Text.Paragraphs.Select(paragraph => Resolved(paragraph, theme))]);
        var first = resolved.Paragraphs.FirstOrDefault(paragraph => paragraph.Text.Length > 0) ?? resolved.Paragraphs[0];
        var run = first.Runs.FirstOrDefault(item => item.Text.Length > 0);
        var backdrop = element.Backdrop;
        var shape = new ShapeObject
        {
            Id = element.Id,
            Shape = backdrop?.Shape ?? ShapeKind.Rectangle,
            NaturalSize = new DocumentSize(element.Bounds.Width, element.Bounds.Height),
            Style = (backdrop?.Style ?? ShapeStyle.Default with { Fill = ShapeFill.None, Line = ShapeLine.None }) with
            {
                Text = ShapeTextStyle.Default with
                {
                    Family = run?.Font ?? Family(first.MajorFont, theme),
                    Size = run?.FontSize ?? first.FontSize,
                    Bold = run?.Bold ?? first.Bold,
                    Italic = run?.Italic ?? first.Italic,
                    Underline = run?.Underline ?? first.Underline,
                    ColorHex = Hex(run?.Color ?? theme.Resolve(ColorRole.Text)),
                    Horizontal = Horizontal(first.Align),
                    Vertical = Vertical(element.Text.Frame.Anchor),
                    Inset = Twip.FromPoints(4),
                },
            },
        };
        return richText.FromRich(shape, resolved);
    }

    private TextParagraph Resolved(TextParagraph paragraph, ITextTheme theme)
    {
        var family = Family(paragraph.MajorFont, theme);
        var colour = paragraph.Color ?? (paragraph.ColorRole is { } role ? theme.Resolve(role) : theme.Resolve(ColorRole.Text));
        var runs = paragraph.Runs.Count > 0 ? paragraph.Runs : [new TextRun(paragraph.Text)];
        return paragraph.WithRuns([.. runs.Select(run => run with
        {
            Font = run.Font ?? (run.ThemeFont is { } slot ? Family(slot.Major, theme) : run.MajorFont ? theme.MajorFont : family),
            FontSize = run.FontSize ?? paragraph.FontSize,
            Bold = run.Bold || paragraph.Bold,
            Italic = run.Italic || paragraph.Italic,
            Underline = run.Underline || paragraph.Underline,
            Strikethrough = run.Strikethrough || paragraph.Strikethrough,
            Color = run.Color ?? (run.ColorRole is { } own ? theme.Resolve(own) : colour),
        })]);
    }

    private string Family(bool major, ITextTheme theme) => major ? theme.MajorFont : theme.MinorFont;

    private string Hex(uint argb) => new ArgbColor(argb).ToHashedHex();

    private TextHorizontalPlacement Horizontal(TextAlign align) => align switch
    {
        TextAlign.Center => TextHorizontalPlacement.Centre,
        TextAlign.Right => TextHorizontalPlacement.Right,
        TextAlign.Justify => TextHorizontalPlacement.Justify,
        _ => TextHorizontalPlacement.Left,
    };

    private TextVerticalPlacement Vertical(TextAnchor anchor) => anchor switch
    {
        TextAnchor.Middle => TextVerticalPlacement.Middle,
        TextAnchor.Bottom => TextVerticalPlacement.Bottom,
        _ => TextVerticalPlacement.Top,
    };
}
