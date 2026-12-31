using Avalonia;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class CapitalLigatureTextTests
{
    private static readonly PulseOffice.Testing.UiThreadSession Session = PulseOffice.Testing.UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    private readonly TextCaretGeometry _carets = new();
    private readonly RunText _text = new();

    private ComposedTextFrame Compose(TextRun run, bool bullet) => new TextFrameComposer(new ListLabels()).Compose(
        new RichText(PlaceholderRole.Body, [new TextParagraph(run.Text) { Runs = [run], Bullet = bullet }]),
        new Rect(0, 0, 20000, 8000), new PlainTheme(), new TextFields(), 1.0);

    [Theory]
    [InlineData(TextCase.Upper, false, "aևb", "AԵՎB")]
    [InlineData(TextCase.Upper, false, "aßb", "ASSB")]
    [InlineData(TextCase.None, true, "aևb", "AԵՎB")]
    [InlineData(TextCase.Capitalize, false, "և բարև", "Եվ Բարև")]
    public void The_ligature_is_drawn_as_two_letters(TextCase letters, bool small, string text, string shown) =>
        Assert.Equal(shown, _text.Shown(new TextRun(text) { Case = letters, SmallCaps = small }, new TextFields()));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public Task Carets_clicks_and_selection_count_the_characters_of_the_document(bool small, bool bullet) => Session.Dispatch(() =>
    {
        var frame = Compose(new TextRun("aևbև") { Case = small ? TextCase.None : TextCase.Upper, SmallCaps = small }, bullet);
        var carets = Enumerable.Range(0, 5).Select(offset => _carets.Caret(frame, new TextPosition(0, offset))).ToList();

        Assert.Equal(5, carets.Select(caret => Math.Round(caret.X)).Distinct().Count());
        Assert.Equal([0, 1, 2, 3, 4], carets.Select(caret => _carets.Hit(frame, caret.Center).Offset));
        Assert.Equal([0, 1, 2, 3, 4], Assert.Single(_carets.Rows(frame, position => position.Offset)).Stops.Select(stop => stop.Index));
        var selected = Assert.Single(_carets.Selection(frame, new TextPosition(0, 1), new TextPosition(0, 2))).Bounds;
        Assert.Equal((carets[1].X, carets[2].X), (selected.Left, selected.Right));
    }, CancellationToken.None);
}
