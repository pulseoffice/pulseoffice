using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Scripting;
using PulseOffice.Shell;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckRecordedPlaceTests
{
    [Fact]
    public void Recording_places_the_slide_and_the_selected_shape()
    {
        var deck = new Presentation();
        var first = new Slide("s1", SlideLayout.Blank);
        var second = new Slide("s2", SlideLayout.Blank);
        deck.AddExisting(first);
        deck.AddExisting(second);
        var shape = new TextElement { Id = "t2", Text = new RichText(PlaceholderRole.Free, [new TextParagraph("b")]), ZOrder = 1 };
        second.Add(new TextElement { Id = "t1", Text = new RichText(PlaceholderRole.Free, [new TextParagraph("a")]), ZOrder = 0 });
        second.Add(shape);
        SlideElement? selected = null;
        var context = new ActiveDeckContext();
        context.Attach(new DeckTarget(deck, new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog()), () => second, () => 1, () => { },
            _ => { }, () => false, () => selected, () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));
        var place = new DeckRecordedPlace(context);

        var goTo = Assert.IsType<ScriptCallStep>(Assert.Single(place.Of(deck)));
        Assert.Equal(("deck", "GoTo"), (goTo.Target, goTo.Method));
        Assert.Equal([2.0], goTo.Arguments);

        selected = shape;
        var select = Assert.IsType<ScriptCallStep>(Assert.Single(place.Of(deck)));
        Assert.Equal("SelectShape", select.Method);
        Assert.Equal([2.0, 2.0], select.Arguments);
        Assert.Empty(place.Of(new Presentation()));
    }
}
