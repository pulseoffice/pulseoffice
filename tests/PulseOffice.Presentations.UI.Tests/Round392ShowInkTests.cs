using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Foundation.Units;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round392ShowInkTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static ShowPointerTools Tools() =>
        new(new ShowInkPen(Color.FromRgb(255, 0, 0), "#FF0000"), point => new DocumentPoint(new Twip((int)point.X * 10), new Twip((int)point.Y * 10)), () => 0.1);

    [Fact]
    public Task The_highlighter_draws_a_wide_translucent_stroke_recorded_for_its_slide() => Session.Dispatch(() =>
    {
        var tools = Tools();
        tools.Arrive(2);
        tools.Choose(ShowPointer.Highlighter);
        tools.Press(new Point(10, 10));
        tools.Move(new Point(50, 10), pressed: true);
        tools.Release();
        tools.Choose(ShowPointer.Pen);
        tools.Press(new Point(0, 0));
        tools.Move(new Point(5, 5), pressed: true);
        tools.Release();

        var strokes = tools.Strokes()[2];
        Assert.Equal(2, strokes.Count);
        Assert.Equal(0.4, strokes[0].Opacity);
        Assert.Equal(180, strokes[0].Width.Value);
        Assert.Equal([new DocumentPoint(new Twip(100), new Twip(100)), new DocumentPoint(new Twip(500), new Twip(100))], strokes[0].Points);
        Assert.Equal("#FF0000", strokes[1].ColorHex);
        Assert.Equal(1, strokes[1].Opacity);

        tools.Erase();
        Assert.False(tools.HasInk);
    }, CancellationToken.None);

    [Fact]
    public void Kept_ink_becomes_freeform_drawings_in_one_undo_step()
    {
        var deck = new Presentation();
        var slide = new Slide("s1", SlideLayout.Blank);
        deck.AddExisting(slide);
        var history = new UndoStack();
        var actions = new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog());
        var stroke = new ShowInkStroke([new DocumentPoint(new Twip(100), new Twip(200)), new DocumentPoint(new Twip(900), new Twip(600))], "#FFE600", new Twip(180), 0.4);

        actions.KeepShowInk(new Dictionary<string, IReadOnlyList<ShowInkStroke>> { [slide.Id] = [stroke, stroke] });

        var drawn = slide.Elements.OfType<ObjectElement>().Where(element => element.Content is FreeformObject).ToList();
        Assert.Equal(2, drawn.Count);
        Assert.Equal(new DocumentRect(new Twip(100), new Twip(200), new Twip(800), new Twip(400)), drawn[0].Bounds);
        Assert.Equal(0.4, ((FreeformObject)drawn[0].Content).Style.Line.Opacity);

        history.Undo();
        Assert.DoesNotContain(slide.Elements, element => element is ObjectElement { Content: FreeformObject });
    }
}
