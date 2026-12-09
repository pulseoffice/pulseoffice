using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class BatteryD3ThemeAllMastersTests
{
    [Fact]
    public void A_theme_for_all_slides_reaches_slides_on_every_master_in_one_step()
    {
        var deck = new Presentation();
        var history = new UndoStack();
        var factory = new SlideFactory();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var second = deck.Master with
        {
            Id = "second",
            Name = "Second",
            Layouts = [.. deck.Master.Layouts.Select(layout => layout with { Id = "second-" + layout.Id })],
        };
        deck.AddMaster(second);
        var slide = factory.Create(deck.NextId(), second, SlideLayout.TitleAndContent);
        slide.MasterId = second.Id;
        deck.AddExisting(slide);
        var actions = new DeckActions(deck, history, factory, new FakeTextCatalog());
        var theme = deck.Theme with { Name = "Other" };

        actions.ApplyTheme(theme, new MasterFactory().CreateStandard(theme) with { Id = "themed" });

        Assert.Same(deck.Master, deck.MasterOf(slide));
        history.Undo();
        Assert.Equal("second", slide.MasterId);
        Assert.False(history.CanUndo);
    }
}
