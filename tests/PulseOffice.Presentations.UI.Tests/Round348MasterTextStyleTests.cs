using PulseOffice.Document.Commands;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348MasterTextStyleTests
{
    [Fact]
    public void Bolding_a_master_title_reaches_the_slides_that_follow_it_and_undoes_in_one_step()
    {
        var themes = new ThemeCatalog();
        var master = new MasterFactory().CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleOnly);
        deck.AddExisting(slide);
        var history = new UndoStack();
        var actions = new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog());
        var layout = master.Template(slide);
        var index = layout.Placeholders.ToList().FindIndex(placeholder => placeholder.Role == PlaceholderRole.Title);
        var wasBold = layout.Placeholders[index].Seed.Bold;

        actions.SetPlaceholderStyle(master, layout.Id, index, seed => seed with { Bold = !seed.Bold });

        Assert.Equal(!wasBold, deck.Master.Template(slide).Placeholders[index].Seed.Bold);
        Assert.All(slide.Placeholder(PlaceholderRole.Title)!.Text.Paragraphs, paragraph => Assert.Equal(!wasBold, paragraph.Bold));
        history.Undo();
        Assert.Equal(wasBold, deck.Master.Template(slide).Placeholders[index].Seed.Bold);
    }
}
