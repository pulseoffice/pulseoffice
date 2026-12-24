using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round414SlideSelectionSpeechTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task Selecting_an_empty_title_placeholder_names_it_as_empty() => Session.Dispatch(() =>
    {
        var deck = new Presentation();
        var factory = new SlideFactory();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        deck.AddExisting(factory.Create(deck.NextId(), deck.Master, SlideLayout.TitleSlide));
        var slide = deck.Slides[0];
        var texts = new TextCatalog(UiLanguage.Italian);
        var canvas = new SlideView(new SlideRenderer(new PulseOffice.UI.Controls.Shapes.DrawingObjectRenderer(), new FakeTextCatalog())) { Deck = deck, Size = deck.Size, Master = deck.Master, Editable = true };
        var speech = new SlideAccessibleSelection(canvas, texts);
        var window = new Window { Content = canvas, Width = 400, Height = 300 };
        window.Show();
        canvas.Show(slide);
        var title = slide.Elements.OfType<TextElement>().First(text => text.Text.Role == PlaceholderRole.Title);

        canvas.SelectedElement = title;

        Assert.EndsWith(texts.Format("a11y.slide.emptyText", texts["deck.placeholder.title"]), speech.AccessibleValue);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
