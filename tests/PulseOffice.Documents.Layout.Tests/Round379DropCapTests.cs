using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round379DropCapTests
{
    [Fact]
    public void The_first_line_says_where_the_drop_cap_ends_and_later_lines_do_not()
    {
        var f = new LayoutFixture(width: 120, height: 400);
        var block = f.Add("Lorem ipsum dolor sit amet consectetur adipiscing", p => p with { DropCap = new DropCap(3, 1) });

        var lines = f.Lines(f.Layout()).Where(line => line.ParagraphId == block.Id).ToList();

        Assert.Equal(1, lines[0].Line.DropCapEnd);
        Assert.All(lines.Skip(1), line => Assert.Equal(0, line.Line.DropCapEnd));
    }
}

public sealed class Round379LineNumberTests
{
    [Fact]
    public void Paragraphs_left_out_of_line_numbering_are_skipped_and_not_counted()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var title = f.Add("Title", p => p);
        var body = f.Add("Body", p => p);
        var layout = f.Layout();

        var numbers = new Queries.LineNumbers().Number(layout, new PulseOffice.Documents.Styles.LineNumbering(1), new Dictionary<string, int>(), new HashSet<string> { title.Id });

        Assert.DoesNotContain(numbers.Keys, line => line.ParagraphId == title.Id);
        Assert.Equal(1, numbers.Single(pair => pair.Key.ParagraphId == body.Id).Value);
    }
}
