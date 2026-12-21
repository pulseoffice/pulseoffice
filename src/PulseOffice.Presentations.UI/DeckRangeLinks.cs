using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public interface IDeckRangeLinks : IRangeLinkHost
{
    int Apply(Presentation deck, DeckActions actions, IReadOnlyList<RangeLinkReading> readings);

    void Relink(Presentation deck, DeckActions actions, IReadOnlyDictionary<string, SheetRangeLink?> links);

    int SlideOf(Presentation deck, string id);
}

public sealed class DeckRangeLinks(IRangePictures pictures, ICellGridConversions grids, ITextCatalog texts) : IDeckRangeLinks
{
    private const string Prefix = "r:";
    private const string Label = "deck.action.links";

    public ModuleKind Module => ModuleKind.Presentations;

    public string UpdateCommand => "deck.tools.updateLinks";

    public IReadOnlyList<LinkedRange> Links(object model) => model is not Presentation deck ? [] :
    [
        .. Linked(deck).Select(entry => new LinkedRange(Prefix + entry.Element.Id, entry.Element.Content.RangeLink!,
            entry.Element.Content is DataTableObject ? RangeLinkForm.Table : RangeLinkForm.Picture)),
    ];

    public bool CanRefresh(OpenDocument document, LinkedRange range) => document?.View is DeckView { IsTyping: false };

    public void Apply(OpenDocument document, IReadOnlyList<RangeLinkReading> readings)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document is { View: DeckView view, Model: Presentation deck }) Apply(deck, view.Actions, readings);
    }

    public int Apply(Presentation deck, DeckActions actions, IReadOnlyList<RangeLinkReading> readings)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(readings);
        var fresh = readings.Select(reading => Linked(deck).FirstOrDefault(entry => Prefix + entry.Element.Id == reading.Range.Id) is { Element: not null } found
                && Refreshed(found.Element, reading) is { } updated ? (found.Slide, Element: updated) : default)
            .Where(entry => entry.Element is not null).ToList();
        if (fresh.Count > 0) Replace(actions, texts["command.deck.tools.updateLinks.title"], fresh);
        return fresh.Count;
    }

    public void Relink(Presentation deck, DeckActions actions, IReadOnlyDictionary<string, SheetRangeLink?> links)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(links);
        var changed = Linked(deck).Where(entry => links.ContainsKey(Prefix + entry.Element.Id))
            .Select(entry => (entry.Slide, entry.Element with { Content = entry.Element.Content with { RangeLink = links[Prefix + entry.Element.Id] } })).ToList();
        if (changed.Count > 0) Replace(actions, texts[Label], changed);
    }

    public int SlideOf(Presentation deck, string id)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return Linked(deck).FirstOrDefault(entry => Prefix + entry.Element.Id == id) is { Slide: { } slide } ? deck.IndexOf(slide) + 1 : 0;
    }

    private ObjectElement? Refreshed(ObjectElement element, RangeLinkReading reading)
    {
        if (element.Content is DataTableObject table)
            return reading.Grid is { } grid
                ? element with { Content = grids.Table(grid, table.Id) with { RangeLink = reading.Link, Style = table.Style, Name = table.Name, Title = table.Title, Description = table.Description } }
                : null;
        if (pictures.Refreshed(element.Content, reading) is not { } updated) return null;
        var size = pictures.Shown(new DocumentSize(element.Bounds.Width, element.Bounds.Height), element.Content, updated);
        return element with { Content = updated, Bounds = new DocumentRect(element.Bounds.Left, element.Bounds.Top, size.Width, size.Height) };
    }

    private void Replace(DeckActions actions, string step, IReadOnlyList<(Slide Slide, ObjectElement Element)> changed)
    {
        using (actions.History.BeginTransaction(step))
            foreach (var (slide, element) in changed)
                actions.ReplaceElement(slide, element, Label);
    }

    private IEnumerable<(Slide Slide, ObjectElement Element)> Linked(Presentation deck) =>
        deck.Slides.SelectMany(slide => slide.Elements.OfType<ObjectElement>().Where(element => element.Content.RangeLink is not null).Select(element => (slide, element)));
}
