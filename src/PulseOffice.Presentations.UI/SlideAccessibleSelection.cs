using Avalonia.Automation.Peers;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Accessibility;

namespace PulseOffice.Presentations.UI;

public sealed class SlideAccessibleSelection : IAccessibleSurface
{
    private readonly SlideView _view;
    private readonly ITextCatalog _texts;
    private readonly Motion.IDeckElementNames _names;

    public SlideAccessibleSelection(SlideView view, ITextCatalog texts, Motion.IDeckElementNames? names = null)
    {
        _names = names ?? new Motion.DeckElementNames(texts ?? throw new ArgumentNullException(nameof(texts)));
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _view.SelectionChanged += (_, _) => AccessibleValueChanged?.Invoke(this, EventArgs.Empty);
        _view.SlideShown += (_, _) => AccessibleValueChanged?.Invoke(this, EventArgs.Empty);
    }

    public AutomationControlType AccessibleRole => AutomationControlType.Pane;

    public string AccessibleValue
    {
        get
        {
            var place = _view.Deck is { } deck && _view.Slide is { } slide && deck.Slides.ToList().IndexOf(slide) is >= 0 and var index
                ? _texts.Format("a11y.slide.place", index + 1, deck.Slides.Count)
                : string.Empty;
            var selected = string.Join("; ", _view.Selection.Select(Describe).Where(text => text.Length > 0));
            return selected.Length == 0 ? place : $"{place}: {selected}";
        }
    }

    public event EventHandler? AccessibleValueChanged;

    private string Describe(SlideElement element) => element switch
    {
        TextElement text when text.Text.PlainText.Length > 0 => text.Text.PlainText,
        TextElement text => _texts.Format("a11y.slide.emptyText", Named(text)),
        ObjectElement { Content: var content } => content.Description is { Length: > 0 } described ? described
            : content.Title is { Length: > 0 } titled ? titled
            : Named(element),
        _ => Named(element),
    };

    private string Named(SlideElement element) =>
        _view.Slide is { } slide && _names.Of(slide, element.Id) is var name && name != element.Id ? name : _texts["a11y.slide.object"];
}
