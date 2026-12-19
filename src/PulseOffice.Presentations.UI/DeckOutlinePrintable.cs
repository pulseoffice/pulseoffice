using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;

namespace PulseOffice.Presentations.UI;

public sealed record DeckOutlineSlide(int Number, string Title, IReadOnlyList<(int Level, string Text)> Body);

public sealed class DeckOutlinePrintable : IPrintableDocument
{
    private const double TitlePoints = 14;
    private const double BodyPoints = 11;
    private const double LineSpacing = 1.3;
    private static readonly Twip LevelIndent = Twip.FromMillimeters(8);
    private static readonly Twip NumberColumn = Twip.FromMillimeters(10);
    private static readonly Twip SlideGap = Twip.FromPoints(8);

    private sealed record Line(string Text, Twip Left, double Points, bool Bold, Twip Top, string? Heading, string? Number);

    private readonly List<List<Line>> _pages = [];
    private readonly string _family;

    public DeckOutlinePrintable(PageSetup setup, IReadOnlyList<DeckOutlineSlide> slides, IPrintTextMeasure measure, ITextWrapper wrapper, string family)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(slides);
        ArgumentNullException.ThrowIfNull(measure);
        ArgumentNullException.ThrowIfNull(wrapper);
        Setup = setup;
        _family = family;
        Paginate(slides, measure, wrapper);
    }

    public PageSetup Setup { get; }

    public int PageCount => _pages.Count;

    public string? Language { get; init; }

    private Twip ContentLeft => Setup.Margins.Left;

    private Twip ContentTop => Setup.Margins.Top;

    private Twip ContentWidth => new(Setup.PageWidth.Value - Setup.Margins.Left.Value - Setup.Margins.Right.Value);

    private int ContentBottom => Setup.PageHeight.Value - Setup.Margins.Bottom.Value;

    private void Paginate(IReadOnlyList<DeckOutlineSlide> slides, IPrintTextMeasure measure, ITextWrapper wrapper)
    {
        var page = new List<Line>();
        var top = ContentTop.Value;
        foreach (var slide in slides)
        {
            var block = new List<(string Text, Twip Left, double Points, bool Bold, int Height, string? Number)>();
            var titleFont = Font(TitlePoints, true);
            var titleLeft = new Twip(ContentLeft.Value + NumberColumn.Value);
            var first = true;
            foreach (var part in Wrap(wrapper, measure, slide.Title.Length == 0 ? " " : slide.Title, titleLeft, titleFont))
            {
                block.Add((part, titleLeft, TitlePoints, true, Height(TitlePoints), first ? slide.Number.ToString(System.Globalization.CultureInfo.CurrentCulture) : null));
                first = false;
            }
            foreach (var (level, text) in slide.Body)
            {
                var left = new Twip(titleLeft.Value + (Math.Max(0, level) + 1) * LevelIndent.Value);
                foreach (var part in Wrap(wrapper, measure, text.Length == 0 ? " " : text, left, Font(BodyPoints, false)))
                    block.Add((part, left, BodyPoints, false, Height(BodyPoints), null));
            }

            var blockHeight = block.Sum(line => line.Height);
            var headingTop = top;
            if (top + Math.Min(blockHeight, block[0].Height) > ContentBottom && page.Count > 0) (page, top) = NewPage(page);
            var heading = slide.Title.Length > 0 ? slide.Title.Split('\n')[0] : slide.Number.ToString(System.Globalization.CultureInfo.CurrentCulture);
            foreach (var (text, left, points, bold, height, number) in block)
            {
                if (top + height > ContentBottom && page.Count > 0) (page, top) = NewPage(page);
                page.Add(new Line(text, left, points, bold, new Twip(top), number is null ? null : heading, number));
                top += height;
            }
            top += SlideGap.Value;
        }
        if (page.Count > 0 || _pages.Count == 0) _pages.Add(page);
    }

    private (List<Line> Page, int Top) NewPage(List<Line> full)
    {
        _pages.Add(full);
        return ([], ContentTop.Value);
    }

    private IReadOnlyList<string> Wrap(ITextWrapper wrapper, IPrintTextMeasure measure, string text, Twip left, PrintFont font) =>
        wrapper.Wrap(text, new Twip(ContentLeft.Value + ContentWidth.Value - left.Value), part => measure.Measure(part, font));

    private static int Height(double points) => Twip.FromPoints(points * LineSpacing).Value;

    private PrintFont Font(double points, bool bold) => new(_family, points, bold);

    public void PaintPage(int index, IPageCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (index < 0 || index >= _pages.Count) return;
        foreach (var line in _pages[index])
        {
            var font = Font(line.Points, line.Bold);
            var height = new Twip(Height(line.Points));
            if (line.Heading is { } heading) canvas.MarkHeading(1, heading, line.Top.Value / 20.0);
            if (line.Number is { } number)
                canvas.DrawText(number, new DocumentRect(ContentLeft, line.Top, NumberColumn, height), font, PrintColor.Black,
                    TextAlignment.Left, TextBaseline.Top);
            canvas.DrawText(line.Text, new DocumentRect(line.Left, line.Top, new Twip(ContentLeft.Value + ContentWidth.Value - line.Left.Value), height),
                font, PrintColor.Black, TextAlignment.Left, TextBaseline.Top);
        }
    }
}
