using PulseOffice.Presentations;
using PulseOffice.Printing;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Rendering;

public interface ISlideStructureTags
{
    PrintTag SlideTag(Slide slide);

    IReadOnlyList<PrintTag> ReadingOrder(Slide slide);

    PrintTag? For(Slide slide, SlideElement? element);

    IPageCanvas Tagged(IPageCanvas canvas, Slide slide, SlideElement? element, SlideElementPlacement? placement = null);
}

public sealed class SlideStructureTags(ISlideTextSegments segments, ITextSegmentTagging tagging) : ISlideStructureTags
{
    public SlideStructureTags() : this(new SlideTextSegments(), new TextSegmentTagging())
    {
    }

    public IPageCanvas Tagged(IPageCanvas canvas, Slide slide, SlideElement? element, SlideElementPlacement? placement = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (element is null || For(slide, element) is not { } container || segments.For(container, element, placement) is not { } found) return canvas;
        return tagging.Wrap(canvas, found);
    }

    public PrintTag SlideTag(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return new PrintTag("slide:" + slide.Id, PrintRole.Slide) { Alternate = slide.Name };
    }

    public IReadOnlyList<PrintTag> ReadingOrder(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return [.. slide.Elements.Where(element => !element.Hidden)
            .OrderBy(element => IsTitle(element) ? 0 : 1)
            .ThenBy(element => element.ZOrder)
            .Select(element => For(slide, element))
            .OfType<PrintTag>()];
    }

    public PrintTag? For(Slide slide, SlideElement? element)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (element is null || !slide.Elements.Any(owned => string.Equals(owned.Id, element.Id, StringComparison.Ordinal))) return null;
        var parent = SlideTag(slide);
        var key = parent.Key + ":" + element.Id;
        return element switch
        {
            TextElement text when IsTitle(text) => new PrintTag(key, PrintRole.Title, parent),
            TextElement text when text.Text.PlainText.Trim().Length == 0 => null,
            TextElement => new PrintTag(key, PrintRole.Section, parent),
            ObjectElement { Content: PulseOffice.Document.Embedding.DataTableObject } => new PrintTag(key, PrintRole.Table, parent),
            ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject shape } when Lettered(shape) => new PrintTag(key, PrintRole.Section, parent)
            {
                Alternate = new[] { shape.Description, shape.Title }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)),
            },
            ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject shape } when Described(shape) is null => null,
            ObjectElement { Content: PulseOffice.Charts.ChartDefinition chart } => new PrintTag(key, PrintRole.Figure, parent)
            {
                Alternate = Described(chart) ?? ChartSummary(chart),
            },
            ObjectElement { Content: var content } => new PrintTag(key, PrintRole.Figure, parent)
            {
                Alternate = new[] { content.Description, content.Title, content.Name }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)),
            },
            _ => null,
        };
    }

    private string? Described(PulseOffice.Document.Embedding.EmbeddedObject content) =>
        new[] { content.Description, content.Title }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));

    private string? ChartSummary(PulseOffice.Charts.ChartDefinition chart) =>
        !string.IsNullOrWhiteSpace(chart.ChartTitle) ? chart.ChartTitle
            : chart.InlineData is { Series.Count: > 0 } data ? string.Join(", ", data.Series.Select(series => series.Name).Where(name => !string.IsNullOrWhiteSpace(name)))
            : null;

    private bool Lettered(PulseOffice.Drawing.Shapes.ShapeObject shape) =>
        shape.Dimension is null
        && (shape.Runs is { Count: > 0 } runs ? string.Concat(runs.Select(run => run.Text)) : shape.Text ?? string.Empty).Trim().Length > 0;

    private bool IsTitle(SlideElement element) => element is TextElement { Text.Role: PlaceholderRole.Title };
}
