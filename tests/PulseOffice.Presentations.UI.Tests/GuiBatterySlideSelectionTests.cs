using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class GuiBatterySlideSelectionTests
{
    private static (Presentation Deck, UndoStack History, ActiveDeckContext Context, SlideSelection Selection) Deck(int slides)
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var history = new UndoStack();
        var factory = new SlideFactory();
        for (var i = 0; i < slides; i++) deck.AddExisting(factory.Create(deck.NextId(), deck.Master.Template(SlideLayout.TitleOnly)));
        var actions = new DeckActions(deck, history, factory, new FakeTextCatalog());
        var selection = new SlideSelection();
        var context = new ActiveDeckContext();
        Slide? Current() => deck.Slides.Count > 1 ? deck.Slides[1] : deck.Slides[0];
        context.Attach(new DeckTarget(deck, actions, Current, () => deck.IndexOf(Current()!), () => { },
            _ => { }, () => false, () => null, () => [], _ => { }, _ => { }, () => null,
            () => Task.CompletedTask, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null)
        {
            SelectedSlides = () => selection.Ordered(deck, Current()),
        });
        return (deck, history, context, selection);
    }

    private static Task Run(ActiveDeckContext context, string id) =>
        new DeckEditCommands(context, null!, null!, new FakeTextCatalog(), null!, null!, null!).GetCommands()
            .Single(command => command.Id == new CommandId(id)).Execute(null!, CancellationToken.None);

    [Fact]
    public async Task Slide_commands_act_on_every_selected_slide_in_one_step()
    {
        var (deck, history, context, selection) = Deck(4);
        var (second, third) = (deck.Slides[1], deck.Slides[2]);
        selection.Pick(deck, second, SlidePick.Only);
        selection.Pick(deck, third, SlidePick.Toggle);

        await Run(context, "deck.slide.hide");
        Assert.True(second.Hidden && third.Hidden);

        await Run(context, "deck.slide.moveUp");
        Assert.Equal([second, third], deck.Slides.Take(2));

        await Run(context, "deck.slide.delete");
        Assert.Equal(2, deck.Slides.Count);
        history.Undo();
        Assert.Equal(4, deck.Slides.Count);
    }
}
