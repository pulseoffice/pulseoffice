using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations.UI.ObjectFormatting;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348MultipleSelectionFormatTests
{
    private static ObjectElement Shape(string id) => new()
    {
        Id = id,
        Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(2), Twip.FromCentimeters(2)),
        Content = new ShapeObject { Id = id, Shape = ShapeKind.Rectangle },
    };

    [Fact]
    public void A_style_change_reaches_every_selected_shape_in_one_step()
    {
        var history = new UndoStack();
        var slide = new Slide("s1", SlideLayout.Blank);
        var deck = new Presentation();
        deck.AddExisting(slide);
        foreach (var id in new[] { "a", "b", "c" }) slide.Add(Shape(id));
        var context = new ActiveDeckContext();
        context.Attach(new DeckTarget(deck, new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog()), () => slide, () => 0, () => { },
            _ => { }, () => false, () => slide.Find("c"), () => [.. slide.Elements], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));

        var format = new DeckFormatSource(context, new FormatEditRounds(), new FakeTextCatalog()).Current!;
        format.ChangeContent("effects.glow", content => content is ShapeObject shape
            ? shape with { Style = shape.Style with { Glow = shape.Style.Glow with { Enabled = true } } } : content);

        Assert.All(slide.Elements.OfType<ObjectElement>(), element => Assert.True(((ShapeObject)element.Content).Style.Glow.Enabled));
        history.Undo();
        Assert.All(slide.Elements.OfType<ObjectElement>(), element => Assert.False(((ShapeObject)element.Content).Style.Glow.Enabled));
    }
}
