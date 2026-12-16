using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class SlideViewArrangeTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task Element_bounds_follow_a_new_size_as_soon_as_the_view_is_arranged() => Session.Dispatch(() =>
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var slide = new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank);
        deck.AddExisting(slide);
        var element = new ObjectElement
        {
            Id = deck.NextId(),
            Bounds = new(Twip.FromCentimeters(4), Twip.FromCentimeters(4), Twip.FromCentimeters(10), Twip.FromCentimeters(4)),
            ZOrder = 0,
            Content = new ShapeObject { Id = "box", Shape = ShapeKind.Rectangle },
        };
        new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog()).InsertObject(slide, element);
        var view = new SlideView(new SlideRenderer(new DrawingObjectRenderer(), new FakeTextCatalog())) { Deck = deck, Size = deck.Size, Width = 900, Height = 600 };
        view.Show(slide);
        var window = new Window { Width = 900, Height = 600, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var wide = view.BoundsOf(element);

        view.Width = 500;
        window.UpdateLayout();

        Assert.True(view.BoundsOf(element).Width < wide.Width * 0.7, $"{wide} -> {view.BoundsOf(element)}");
        window.Close();
    }, CancellationToken.None);
}
