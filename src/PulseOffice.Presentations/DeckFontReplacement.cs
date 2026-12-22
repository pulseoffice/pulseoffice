using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IDeckFontReplacement
{
    IReadOnlyList<string> Used(Presentation deck);

    SlideElement Replace(SlideElement element, string from, string to);
}

public sealed class DeckFontReplacement : IDeckFontReplacement
{
    public IReadOnlyList<string> Used(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return [.. deck.Slides.SelectMany(slide => slide.Elements).SelectMany(Fonts).OfType<string>()
            .Where(font => !string.IsNullOrWhiteSpace(font))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    public SlideElement Replace(SlideElement element, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentException.ThrowIfNullOrWhiteSpace(from);
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        string? Swap(string? font) => font is not null && string.Equals(font, from, StringComparison.OrdinalIgnoreCase) ? to : font;
        return element switch
        {
            TextElement text when Fonts(text).Contains(from, StringComparer.OrdinalIgnoreCase) => text with
            {
                Text = text.Text with
                {
                    Paragraphs = [.. text.Text.Paragraphs.Select(paragraph => paragraph with
                    {
                        Runs = [.. paragraph.Runs.Select(run => run with { Font = Swap(run.Font) })],
                    })],
                },
            },
            ObjectElement { Content: ShapeObject shape } placed when Fonts(placed).Contains(from, StringComparer.OrdinalIgnoreCase) => placed with
            {
                Content = shape with
                {
                    Style = shape.Style with { Text = shape.Style.Text with { Family = Swap(shape.Style.Text.Family)! } },
                    Runs = shape.Runs is { } runs ? [.. runs.Select(run => run with { Family = Swap(run.Family) })] : null,
                },
            },
            _ => element,
        };
    }

    private static IEnumerable<string?> Fonts(SlideElement element) => element switch
    {
        TextElement text => text.Text.Paragraphs.SelectMany(paragraph => paragraph.Runs).Select(run => run.Font),
        ObjectElement { Content: ShapeObject shape } => (shape.Runs ?? []).Select(run => run.Family).Prepend(shape.Style.Text.Family),
        _ => [],
    };
}
