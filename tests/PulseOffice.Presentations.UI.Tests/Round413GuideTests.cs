using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round413GuideTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static (SlideView Canvas, Window Window, Presentation Deck) Open()
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        deck.Grid.AddGuide(new SlideGuide(false, deck.Size.Width.Value / 2));
        var canvas = new SlideView(new SlideRenderer(new PulseOffice.UI.Controls.Shapes.DrawingObjectRenderer(), new FakeTextCatalog()))
        {
            Deck = deck, Size = deck.Size, Master = deck.Master, Grid = deck.Grid, Editable = true, Margin = new Thickness(100),
        };
        var window = new Window { Width = 800, Height = 600, Content = canvas };
        window.Show();
        canvas.Show(deck.Slides[0]);
        Dispatcher.UIThread.RunJobs();
        return (canvas, window, deck);
    }

    [Fact]
    public Task A_guide_dragged_off_the_slide_is_removed() => Session.Dispatch(() =>
    {
        var (canvas, window, deck) = Open();
        var middle = canvas.TranslatePoint(new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2), window)!.Value;

        window.MouseDown(middle, MouseButton.Left);
        window.MouseMove(new Point(10, middle.Y));
        window.MouseUp(new Point(10, middle.Y), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(deck.Grid.Guides);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_guide_moved_within_the_slide_stays() => Session.Dispatch(() =>
    {
        var (canvas, window, deck) = Open();
        var middle = canvas.TranslatePoint(new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2), window)!.Value;

        window.MouseDown(middle, MouseButton.Left);
        window.MouseMove(middle + new Point(30, 0));
        window.MouseUp(middle + new Point(30, 0), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(deck.Grid.Guides);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_guide_pulled_while_one_rests_on_the_edge_leaves_the_others_alone() => Session.Dispatch(() =>
    {
        var (canvas, window, deck) = Open();
        deck.Grid.ClearGuides();
        var kept = new SlideGuide(false, deck.Size.Width.Value / 2);
        deck.Grid.AddGuide(new SlideGuide(true, 0));
        deck.Grid.AddGuide(kept);
        canvas.PointerPressed += (_, e) => canvas.BeginGuide(true, e.Pointer);

        window.MouseDown(new Point(200, 300), MouseButton.Left);
        window.MouseUp(new Point(200, 300), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([kept], deck.Grid.Guides);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void Adding_moving_out_and_clearing_guides_announce_a_change()
    {
        var grid = new GridSettings();
        var changes = 0;
        grid.GuidesChanged += (_, _) => changes++;

        grid.AddGuide(new SlideGuide(true, 10));
        grid.RemoveGuide(0);
        grid.AddGuide(new SlideGuide(false, 20));
        grid.ClearGuides();
        grid.ClearGuides();

        Assert.Equal(4, changes);
    }
}
