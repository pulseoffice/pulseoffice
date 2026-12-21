using Avalonia;
using Avalonia.Media;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class W22RightToLeftEditingTests
{
    private static readonly PulseOffice.Testing.UiThreadSession Session = PulseOffice.Testing.UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    private readonly TextCaretGeometry _carets = new();

    private ComposedTextFrame Compose(string text, TextAlign align = TextAlign.Left) => new TextFrameComposer(new ListLabels()).Compose(
        new RichText(PlaceholderRole.Body, [new TextParagraph(text) { Direction = TextDirection.RightToLeft, Align = align }]),
        new Rect(0, 0, 20000, 8000), new PlainTheme(), new TextFields(), 1.0);

    private Rect Area(ComposedTextFrame frame, int from, int to) =>
        Assert.Single(_carets.Selection(frame, new TextPosition(0, from), new TextPosition(0, to))).Bounds;

    [Theory]
    [InlineData(TextAlign.Left)]
    [InlineData(TextAlign.Center)]
    public Task The_first_word_of_a_right_to_left_paragraph_is_the_rightmost(TextAlign align) => Session.Dispatch(() =>
    {
        var frame = Compose("\u05e9\u05dc\u05d5\u05dd \u05d8\u05d5\u05d1", align);
        var segment = frame.Lines[0].Segments[0];
        var ink = segment.Text.BuildGeometry(frame.Origin(0, segment))!.Bounds;

        var first = Area(frame, 0, 4);
        var last = Area(frame, 5, 8);

        Assert.True(first.Left > last.Right, $"{first} {last}");
        Assert.InRange(first.Right, ink.Right - 60, ink.Right + 60);
        Assert.InRange(last.Left, ink.Left - 60, ink.Left + 60);
    }, CancellationToken.None);

    [Fact]
    public Task The_caret_advances_leftwards_and_a_click_finds_it() => Session.Dispatch(() =>
    {
        var frame = Compose("\u05e9\u05dc\u05d5\u05dd");
        var carets = Enumerable.Range(0, 5).Select(offset => _carets.Caret(frame, new TextPosition(0, offset))).ToList();

        Assert.Equal(carets.Select(caret => caret.X).OrderDescending(), carets.Select(caret => caret.X));
        Assert.Equal(5, carets.Select(caret => Math.Round(caret.X)).Distinct().Count());
        Assert.Equal([0, 1, 2, 3, 4], carets.Select(caret => _carets.Hit(frame, caret.Center).Offset));
    }, CancellationToken.None);

    [Fact]
    public void The_left_arrow_follows_a_right_to_left_row_into_the_next_one()
    {
        IReadOnlyList<CaretRow> rows =
        [
            new([new(0, 30), new(1, 20), new(2, 10)]),
            new([new(3, 30), new(4, 20)]),
        ];
        var navigation = new CaretRowNavigation();

        Assert.Equal(1, navigation.Move(rows, 0, null, CaretMove.Previous, 2).Index);
        Assert.Equal(3, navigation.Move(rows, 2, null, CaretMove.Previous, 2).Index);
        Assert.Equal(2, navigation.Move(rows, 3, null, CaretMove.Next, 2).Index);
    }

    [Fact]
    public Task An_unwrapped_right_to_left_text_has_finite_highlights() => Session.Dispatch(() =>
    {
        var text = new FormattedText("abc de", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.RightToLeft, new Typeface("Inter"), 20, Brushes.Black)
        {
            MaxTextWidth = double.PositiveInfinity,
        };

        var area = text.SafeHighlight(new Point(100, 0), 0, 3)!.Bounds;

        Assert.InRange(area.Left, 98, 102);
        Assert.True(double.IsPositiveInfinity(text.MaxTextWidth));
    }, CancellationToken.None);
}
