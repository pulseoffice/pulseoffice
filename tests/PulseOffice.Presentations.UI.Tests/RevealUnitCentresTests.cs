using Avalonia;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class RevealUnitCentresTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class PlainTheme : ITextTheme
    {
        public uint Resolve(ColorRole role) => 0xFF000000;

        public string MajorFont => "Inter";

        public string MinorFont => "Inter";
    }

    [Fact]
    public Task Each_word_of_an_iterated_zoom_scales_about_its_own_centre() => Session.Dispatch(() =>
    {
        var element = new TextElement { Id = "t", Text = new RichText(PlaceholderRole.Body, [new TextParagraph("ab cd")]) };
        var units = new TextIterationReveal().UnitIndices(element, TextIterationUnit.Word);

        var centres = new RevealUnitCentres(new TextFrameComposer(new ListLabels()))
            .Centres(element.Text, units, new HashSet<int>(units), new Rect(0, 0, 4000, 1000), new PlainTheme(), new TextFields(), 1.0);

        Assert.True(centres.Count >= 2);
        var ordered = centres.OrderBy(entry => entry.Key).Select(entry => entry.Value.X).ToArray();
        Assert.True(ordered[^1] > ordered[0]);
    }, CancellationToken.None);
}
