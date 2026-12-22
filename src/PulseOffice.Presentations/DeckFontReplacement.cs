using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IDeckFontReplacement
{
    IReadOnlyList<string> Used(Presentation deck);

    SlideElement Replace(SlideElement element, string from, string to);

    Theme Replace(Theme theme, string from, string to);

    SlideMaster Replace(SlideMaster master, string from, string to);
}

public sealed class DeckFontReplacement : IDeckFontReplacement
{
    public IReadOnlyList<string> Used(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var themes = deck.Masters.Select(master => deck.ThemeOfMaster(master)).Prepend(deck.Theme)
            .SelectMany(theme => new string?[] { theme.Fonts.Major, theme.Fonts.Minor });
        var masters = deck.Masters.SelectMany(master => master.Objects.Concat(master.Layouts.SelectMany(layout => layout.Objects)));
        return [.. deck.Slides.SelectMany(slide => slide.Elements).Concat(masters).SelectMany(Fonts).Concat(themes).OfType<string>()
            .Where(font => !string.IsNullOrWhiteSpace(font))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    public Theme Replace(Theme theme, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var major = Same(theme.Fonts.Major, from) ? to : theme.Fonts.Major;
        var minor = Same(theme.Fonts.Minor, from) ? to : theme.Fonts.Minor;
        return major == theme.Fonts.Major && minor == theme.Fonts.Minor ? theme : theme with { Fonts = theme.Fonts with { Major = major, Minor = minor } };
    }

    public SlideMaster Replace(SlideMaster master, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(master);
        var theme = Replace(master.Theme, from, to);
        var objects = Swapped(master.Objects, from, to);
        var layouts = master.Layouts.Select(layout => Swapped(layout.Objects, from, to) is var swapped && ReferenceEquals(swapped, layout.Objects) ? layout : layout with { Objects = swapped }).ToList();
        return ReferenceEquals(theme, master.Theme) && ReferenceEquals(objects, master.Objects) && layouts.SequenceEqual(master.Layouts, ReferenceEqualityComparer.Instance)
            ? master
            : master with { Theme = theme, Objects = objects, Layouts = layouts };
    }

    private IReadOnlyList<SlideElement> Swapped(IReadOnlyList<SlideElement> elements, string from, string to)
    {
        var swapped = elements.Select(element => Replace(element, from, to)).ToList();
        return swapped.SequenceEqual(elements, ReferenceEqualityComparer.Instance) ? elements : swapped;
    }

    private static bool Same(string? font, string name) => font is not null && string.Equals(font, name, StringComparison.OrdinalIgnoreCase);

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
