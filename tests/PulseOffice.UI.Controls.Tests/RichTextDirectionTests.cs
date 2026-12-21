using Avalonia;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RichTextDirectionTests
{
    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    private TypesetSegment Segment(TextParagraph paragraph) =>
        new TextFrameComposer(new ListLabels()).Compose(
            new RichText(PlaceholderRole.Body, [paragraph]), new Rect(0, 0, 20000, 8000), new PlainTheme(), new TextFields(), 1.0).Lines[0].Segments[0];

    [Fact]
    public Task A_right_to_left_paragraph_flows_right_to_left_and_starts_on_the_right() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var segment = Segment(new TextParagraph("שלום") { Direction = TextDirection.RightToLeft });

        Assert.Equal(FlowDirection.RightToLeft, segment.Text.FlowDirection);
        Assert.Equal(TextAlignment.Start, segment.Text.TextAlignment);
    }, CancellationToken.None);

    [Fact]
    public Task The_start_margin_of_a_right_to_left_paragraph_is_on_the_right() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var segment = Segment(new TextParagraph("שלום") { Direction = TextDirection.RightToLeft, MarginLeft = 50, MarginRight = 10 });

        Assert.Equal(10 * ParagraphTypesetter.PointToTwip, segment.X, 3);
    }, CancellationToken.None);

    [Fact]
    public Task Left_to_right_paragraphs_keep_their_flow() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var segment = Segment(new TextParagraph("abc") { Align = TextAlign.Right });

        Assert.Equal(FlowDirection.LeftToRight, segment.Text.FlowDirection);
        Assert.Equal(TextAlignment.End, segment.Text.TextAlignment);
    }, CancellationToken.None);

    [Fact]
    public void The_formatter_sets_and_reads_the_paragraph_direction()
    {
        var formatter = new RichTextFormatter();
        var text = new RichText(PlaceholderRole.Body, [new TextParagraph("a"), new TextParagraph("b")]);

        var turned = formatter.SetDirection(text, null, TextDirection.RightToLeft);

        Assert.All(turned.Paragraphs, paragraph => Assert.Equal(TextDirection.RightToLeft, paragraph.Direction));
        Assert.Equal(TextDirection.RightToLeft, formatter.ReadParagraph(turned, null).Direction);
        Assert.Equal(TextDirection.LeftToRight, formatter.ReadParagraph(text, null).Direction);
    }

    private const double Frame = 6000;

    private IReadOnlyList<(string Text, double Left, double Right)> Pieces(string text, TextParagraph shape) =>
        [.. new TextFrameComposer(new ListLabels()).Compose(new RichText(PlaceholderRole.Body, [shape with { Text = text }]), new Rect(0, 0, Frame, 8000), new PlainTheme(), new TextFields(), 1.0)
            .Lines[0].Segments.Where(segment => segment.Y == 0).Select(segment =>
            {
                var shown = text[segment.Start..segment.End];
                var spaces = segment.Text.WidthIncludingTrailingWhitespace - segment.Text.Width;
                return (shown.Trim(), segment.X + (segment.Text.FlowDirection == FlowDirection.RightToLeft ? spaces : 0), segment.X + segment.Text.WidthIncludingTrailingWhitespace);
            })];

    private TextFrameArea Area(TextParagraph paragraph) => new TextFrameGeometry().Area(new Rect(0, 0, Frame, 8000), new RichText(PlaceholderRole.Body, [paragraph]).Frame, 1);

    [Fact]
    public Task Tabbed_right_to_left_text_runs_from_the_right_edge_to_the_left() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var paragraph = new TextParagraph(string.Empty) { Direction = TextDirection.RightToLeft, FontSize = 12, MarginLeft = 20 };
        var pieces = Pieces("אב\tגד", paragraph);

        Assert.Equal(["אב", "גד"], pieces.Select(piece => piece.Text));
        Assert.Equal(Area(paragraph).Inner.Width - 20 * ParagraphTypesetter.PointToTwip, pieces[0].Right, 1);
        Assert.True(pieces[1].Right < pieces[0].Left);
    }, CancellationToken.None);

    [Fact]
    public Task Justified_right_to_left_words_run_leftwards_and_an_embedded_phrase_keeps_its_order() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var paragraph = new TextParagraph(string.Empty) { Direction = TextDirection.RightToLeft, FontSize = 12, Align = TextAlign.Justify };
        var pieces = Pieces("אב red fox גד " + string.Join(' ', Enumerable.Repeat("הוזח", 30)), paragraph);
        (string Text, double Left, double Right) Word(string text) => pieces.First(piece => piece.Text == text);

        Assert.Equal(Area(paragraph).Inner.Width, Word("אב").Right, 1);
        Assert.True(Word("אב").Left > Word("fox").Right);
        Assert.True(Word("fox").Left > Word("red").Right);
        Assert.True(Word("red").Left > Word("גד").Right);
        Assert.Equal(0, pieces.Min(piece => piece.Left), 1);
    }, CancellationToken.None);

    [Fact]
    public Task The_first_line_indent_of_a_right_to_left_paragraph_is_on_the_right() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var plain = Segment(new TextParagraph("שלום") { Direction = TextDirection.RightToLeft, FontSize = 12 });
        var indented = Segment(new TextParagraph("שלום") { Direction = TextDirection.RightToLeft, FontSize = 12, Indent = 30 });

        Assert.Equal(plain.X, indented.X, 3);
        Assert.Equal(plain.Text.MaxTextWidth - 30 * ParagraphTypesetter.PointToTwip, indented.Text.MaxTextWidth, 3);
    }, CancellationToken.None);
}
