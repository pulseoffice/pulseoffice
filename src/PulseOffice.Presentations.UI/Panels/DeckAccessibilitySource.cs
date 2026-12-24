using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI.Panels;

public sealed class DeckAccessibilitySource : IListPanelSource
{
    private const string TitleKey = "title";

    private readonly IActiveDeckContext _context;
    private readonly IAlternativeTextCheck _alternative;
    private readonly IDialogService _dialogs;
    private readonly ITextCatalog _texts;
    private readonly PulseOffice.UI.Controls.Objects.IObjectNames _objects;
    private DeckTarget? _seen;

    public DeckAccessibilitySource(IActiveDeckContext context, IAlternativeTextCheck alternative, IDialogService dialogs, ITextCatalog texts,
        PulseOffice.UI.Controls.Objects.IObjectNames? objects = null)
    {
        _objects = objects ?? new PulseOffice.UI.Controls.Objects.ObjectNames(texts ?? throw new ArgumentNullException(nameof(texts)));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _alternative = alternative ?? throw new ArgumentNullException(nameof(alternative));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _seen = context.Target;
        context.Changed += (_, _) =>
        {
            if (ReferenceEquals(_seen?.Deck, context.Target?.Deck)) return;
            _seen = context.Target;
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public string Name => _texts["panel.accessibility.title"];

    public string EmptyText => _texts["folio.accessibility.clean"];

    public string? Hint => _texts["accessibility.panelHint"];

    public string? DefaultAction => ListPanelActions.Fix;

    public IReadOnlyList<ListPanelAction> Actions =>
        [new ListPanelAction(ListPanelActions.Fix, "panel.style.edit", _texts["listPanel.fix"])];

    public UndoStack? History => _context.Target?.Actions.History;

    public IReadOnlyList<ListPanelRow> Rows()
    {
        if (_context.Target is not { } target) return [];
        var deck = target.Deck;
        var rows = new List<ListPanelRow>();
        if (string.IsNullOrWhiteSpace(deck.Properties.Title))
            rows.Add(new ListPanelRow(TitleKey, _texts["folio.accessibility.missingTitle"]) { CanGoTo = false });
        for (var index = 0; index < deck.Slides.Count; index++)
        {
            var slide = deck.Slides[index];
            var place = _texts.Format("deck.accessibility.slide", index + 1);
            if (!HasTitle(slide))
                rows.Add(new ListPanelRow(Key(index, null), _texts["deck.accessibility.missingSlideTitle"], place));
            rows.AddRange(slide.Elements.OfType<ObjectElement>().Where(element => _alternative.Missing(element.Content))
                .Select(element => new ListPanelRow(Key(index, element.Id), _texts["folio.accessibility.missingAltText"], place + " · " + _objects.Readable(element.Content, slide.InZOrder().OfType<ObjectElement>().Select(other => other.Content)))));
        }
        return rows;
    }

    public bool CanAct(string action, ListPanelRow? row) =>
        row is not null && _context.Target is not null && (row.Key == TitleKey || Find(row) is not null);

    public async Task ActAsync(string action, ListPanelRow? row, CancellationToken ct)
    {
        if (row is null || _context.Target is not { } target) return;
        if (row.Key == TitleKey)
        {
            if (await AskAsync(_texts["folio.accessibility.fix.title"], ct).ConfigureAwait(true) is not { } title) return;
            var properties = target.Deck.Properties;
            var before = properties.Title;
            properties.Title = title;
            target.Actions.History.Push(new DelegateAction(_texts["listPanel.fix"], redo: () => properties.Title = title, undo: () => properties.Title = before));
            return;
        }
        if (Find(row) is not { } found) return;
        if (found.Element is not { } element)
        {
            if (await AskAsync(_texts["deck.accessibility.fix.slideTitle"], ct).ConfigureAwait(true) is { } name) target.Actions.RenameSlide(found.Slide, name);
            return;
        }
        if (await AskAsync(_texts["folio.accessibility.fix.altText"], ct).ConfigureAwait(true) is not { } description) return;
        target.Actions.ReplaceElement(found.Slide, element with { Content = element.Content with { Description = description } }, "listPanel.fix");
    }

    public void GoTo(ListPanelRow row)
    {
        if (_context.Target is not { } target || Find(row) is not { } found) return;
        target.GoToSlide(found.Index);
        if (found.Element is { } element) target.Select([element]);
    }

    private async Task<string?> AskAsync(string label, CancellationToken ct)
    {
        var values = await _dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(_texts["folio.accessibility.fix.explanation"], [new TextField("value", label, string.Empty)], _texts),
            new DialogOptions { TitleKey = "panel.accessibility.title" }, ct).ConfigureAwait(true);
        return values?["value"] is string text && text.Trim() is { Length: > 0 } trimmed ? trimmed : null;
    }

    private (int Index, Slide Slide, ObjectElement? Element)? Find(ListPanelRow row)
    {
        if (_context.Target is not { } target) return null;
        var slides = target.Deck.Slides;
        for (var index = 0; index < slides.Count; index++)
        {
            if (row.Key == Key(index, null)) return (index, slides[index], null);
            if (slides[index].Elements.OfType<ObjectElement>().FirstOrDefault(element => Key(index, element.Id) == row.Key) is { } element)
                return (index, slides[index], element);
        }
        return null;
    }

    private static bool HasTitle(Slide slide) =>
        !string.IsNullOrWhiteSpace(slide.Name)
        || slide.Elements.OfType<TextElement>().Any(element => element.Text.Role == PlaceholderRole.Title && !string.IsNullOrWhiteSpace(element.Text.PlainText));

    private static string Key(int slide, string? element) =>
        slide.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (element ?? "slide");
}
