using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class LineNumberColumnOrderTests
{
    private static LineBox Line(string paragraph, double left, double top) =>
        new(new ComposedLine(paragraph, 0, 1, 1, 100, 12, 10, 2,
            [new GlyphRun(GlyphRunKind.Text, new PulseOffice.Documents.Layout.Measurement.FontKey("Liberation Serif", 10, false, false), "x", 0, 0, 0, [5])]), left, top) { Story = StoryKind.Body };

    [Fact]
    public void Lines_are_counted_down_each_column_before_the_next_and_then_below_the_section()
    {
        var above = Line("above", 72, 72);
        var left = new[] { Line("l1", 72, 100), Line("l2", 72, 112) };
        var right = new[] { Line("r1", 282, 100), Line("r2", 282, 112) };
        var below = Line("below", 72, 140);
        var content = new LayoutRect(72, 72, 400, 600);
        var body = new PageContent
        {
            Lines = [above, left[0], right[0], left[1], right[1], below],
            Columns = [new AreaBox(AreaKind.Column, new LayoutRect(72, 100, 190, 24), []), new AreaBox(AreaKind.Column, new LayoutRect(282, 100, 190, 24), [])],
            Body = content,
        };
        var page = new PageBox(0, "Standard", 600, 800, content, body, new PageStart(0, 0, "Standard"), PageStories.None);

        var numbers = new LineNumbers().Number(new DocumentLayout([page], []), new LineNumbering(1), new Dictionary<string, int>());

        Assert.Equal([1, 2, 3, 4, 5, 6], new[] { above, left[0], left[1], right[0], right[1], below }.Select(line => numbers[line]));
    }
}
