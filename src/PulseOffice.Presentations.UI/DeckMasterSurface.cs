using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public enum MasterObjectScope
{
    Layout,
    Master,
}

public interface IDeckMasterSurface
{
    Slide Slide { get; }

    void Place(SlideElement element);
}

internal sealed class DeckMasterSurface : IDeckMasterSurface
{
    private const int ObjectLayer = -100000;

    private readonly DeckActions actions;
    private readonly SlideMaster master;
    private readonly SlideLayoutTemplate layout;
    private readonly MasterObjectScope scope;
    private readonly Action<string> placed;

    public DeckMasterSurface(DeckActions actions, SlideMaster master, SlideLayoutTemplate layout, MasterObjectScope scope, Slide placeholders, Action<string> placed)
    {
        this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
        this.master = master ?? throw new ArgumentNullException(nameof(master));
        this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
        this.scope = scope;
        this.placed = placed ?? throw new ArgumentNullException(nameof(placed));
        Slide = placeholders ?? throw new ArgumentNullException(nameof(placeholders));
        PlaceholderIds = [.. placeholders.Elements.OfType<TextElement>().Select(element => element.Id)];
        var objects = (layout.HideMasterObjects ? [] : master.Objects).Concat(layout.Objects).ToList();
        for (var index = 0; index < objects.Count; index++) placeholders.Add(objects[index] with { ZOrder = ObjectLayer + index });
        Displayed = master with
        {
            Objects = [],
            Layouts = [.. master.Layouts.Select(each => string.Equals(each.Id, layout.Id, StringComparison.Ordinal) ? each with { Objects = [] } : each)],
        };
    }

    public Slide Slide { get; }

    public SlideMaster Displayed { get; }

    public IReadOnlyList<string> PlaceholderIds { get; }

    public bool Owns(string elementId) => Source(elementId) is not null;

    public void Place(SlideElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (scope == MasterObjectScope.Master) actions.Layouts.SetMasterObjects(master, [.. master.Objects, element with { ZOrder = master.Objects.Count }], "deck.action.insertMasterObject");
        else actions.Layouts.SetLayoutObjects(master, layout.Id, [.. layout.Objects, element with { ZOrder = layout.Objects.Count }], "deck.action.insertMasterObject");
        placed(element.Id);
    }

    public void Move(string elementId, DocumentRect bounds) =>
        Change(elementId, element => element with { Bounds = bounds }, "deck.action.moveMasterObject");

    public void Remove(string elementId) => Change(elementId, null, "deck.action.removeMasterObject");

    private void Change(string elementId, Func<SlideElement, SlideElement>? change, string labelKey)
    {
        switch (Source(elementId))
        {
            case MasterObjectScope.Master:
                actions.Layouts.SetMasterObjects(master, Changed(master.Objects, elementId, change), labelKey);
                break;
            case MasterObjectScope.Layout:
                actions.Layouts.SetLayoutObjects(master, layout.Id, Changed(layout.Objects, elementId, change), labelKey);
                break;
        }
    }

    private IReadOnlyList<SlideElement> Changed(IReadOnlyList<SlideElement> objects, string elementId, Func<SlideElement, SlideElement>? change) =>
        [.. objects.Where(element => change is not null || !string.Equals(element.Id, elementId, StringComparison.Ordinal))
            .Select(element => change is not null && string.Equals(element.Id, elementId, StringComparison.Ordinal) ? change(element) : element)];

    private MasterObjectScope? Source(string elementId) =>
        layout.Objects.Any(element => string.Equals(element.Id, elementId, StringComparison.Ordinal)) ? MasterObjectScope.Layout
        : !layout.HideMasterObjects && master.Objects.Any(element => string.Equals(element.Id, elementId, StringComparison.Ordinal)) ? MasterObjectScope.Master
        : null;
}
