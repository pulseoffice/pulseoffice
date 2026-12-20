using PulseOffice.Printing;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckPrintLayoutTests
{
    [Fact]
    public void The_print_dialog_offers_the_deck_layouts_and_builds_the_chosen_one_with_hidden_slides_on_request()
    {
        var deck = new Presentation();
        deck.Master = new MasterFactory().CreateStandard(deck.Theme);
        var slide = new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank);
        slide.Hidden = true;
        deck.AddExisting(slide);
        var publisher = new RecordingPublisher();
        var operations = new DeckDocumentOperations(publisher, null!, null!, null!,
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), null!);
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Presentations, "Deck",
            new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = deck };

        var profile = operations.Print(document);
        operations.BuildPrintable(document, new PrintContent(1, false, true));

        Assert.Equal(9, profile.Layouts.Count);
        Assert.NotNull(profile.IncludeHiddenLabel);
        Assert.Equal((DeckExportLayout.Notes, true), publisher.Printed);
    }

    private sealed class RecordingPublisher : IDeckPublisher
    {
        public (DeckExportLayout, bool)? Printed { get; private set; }

        public int ExportWidth => 1600;

        public string SuggestedName(Presentation deck) => "Deck";

        public ISlideImageRenderer Renderer() => throw new NotSupportedException();

        public IPrintableDocument BuildPrintable(Presentation deck, DeckExportLayout layout, bool includeHidden = false)
        {
            Printed = (layout, includeHidden);
            return null!;
        }

        public IPrintableDocument BuildEverySlide(Presentation deck) => throw new NotSupportedException();

        public IPrintableDocument BuildExportable(Presentation deck, DeckExportLayout layout, bool includeHidden = false) => throw new NotSupportedException();

        public string BuildHtml(Presentation deck) => throw new NotSupportedException();

        public int WriteHtml(Presentation deck, TextWriter writer) => throw new NotSupportedException();

        public IReadOnlyList<string> SvgSlides(Presentation deck, IReadOnlyList<Slide> slides) => throw new NotSupportedException();
    }
}
