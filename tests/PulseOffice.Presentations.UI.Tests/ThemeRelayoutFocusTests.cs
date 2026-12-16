using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class ThemeRelayoutFocusTests
{
    [Fact]
    public void Applying_and_undoing_a_theme_replaces_slides_without_moving_the_focus()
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
        var originals = Enumerable.Range(0, 3).Select(_ =>
        {
            var slide = factory.Create(deck.NextId(), second, SlideLayout.TitleAndContent);
            slide.MasterId = second.Id;
            deck.AddExisting(slide);
            return slide;
        }).ToList();
        var actions = new DeckActions(deck, history, factory, new FakeTextCatalog());
        var focused = new List<Slide>();
        var replaced = new List<SlideReplacement>();
        actions.SlideFocusRequested += (_, slide) => focused.Add(slide);
        actions.SlideReplaced += (_, replacement) => replaced.Add(replacement);
        var theme = deck.Theme with { Name = "Other" };

        actions.ApplyTheme(theme, new MasterFactory().CreateStandard(theme) with { Id = "themed" });
        history.Undo();

        Assert.Empty(focused);
        Assert.Equal(6, replaced.Count);
        Assert.Equal(originals, deck.Slides);
        Assert.All(originals, slide => Assert.Contains(replaced, replacement => ReferenceEquals(replacement.After, slide)));
    }
}
