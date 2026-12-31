using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckViewState(Presentation deck, DeckActions actions, ITextCatalog texts, SlideView canvas, DeckViewOptions options)
{
    public Presentation Deck => deck;

    public DeckActions Actions => actions;

    public ITextCatalog Texts => texts;

    public SlideView Canvas => canvas;

    public DeckViewOptions Options => options;

    public Avalonia.Controls.Canvas Overlay { get; } = new();

    public Slide? Current { get; set; }

    public SlideSelection Slides { get; } = new();

    public IReadOnlyList<Slide> DraggedSlides(Slide pressed) =>
        Slides.Marks(pressed, Current) ? Slides.Ordered(Deck, Current) : [pressed];

    private SlideElement? _selected;

    public SlideElement? Selected
    {
        get => _selected;
        set
        {
            var before = _selected;
            _selected = value;
            if (before?.Id != value?.Id || KindOf(before) != KindOf(value)) SelectedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? SelectedChanged;

    private static Type? KindOf(SlideElement? element) => element is ObjectElement placed ? placed.Content.GetType() : element?.GetType();

    public TextElement? SelectedText { get; set; }

    public TextElement? Editing { get; set; }

    public DeckViewMode Mode { get; set; } = DeckViewMode.Normal;

    public string? MasterLayoutId { get; set; }

    public int? MasterPlaceholderIndex { get; set; }

    public string? EditedMasterId { get; set; }

    public MasterObjectScope MasterObjectScope { get; set; }

    public IDeckMasterSurface? MasterSurface { get; set; }

    public string? MasterSelectedObjectId { get; set; }

    public DeckTarget? Target { get; set; }

    public bool EditsMaster => Mode is DeckViewMode.Master or DeckViewMode.NotesMaster or DeckViewMode.HandoutMaster;

    public Func<ChosenChrome?> MasterChrome { get; set; } = () => null;

    public ChromeKind? MasterChromeKind { get; set; }

    public bool MasterKeepsFocus { get; set; }

    public bool Syncing { get; set; }

    public bool EditorMenuOpen { get; set; }

    public SlideChrome ChromeFor(Slide? slide) =>
        slide is null ? default
        : new HeaderFooterResolver().Resolve(deck.HeaderFooter, slide, deck.NumberOf(slide), DateTime.Now, deck.MasterOf(slide).Elements, deck.TextLanguage);
}
