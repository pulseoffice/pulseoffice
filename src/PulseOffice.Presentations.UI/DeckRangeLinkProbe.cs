using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;

namespace PulseOffice.Presentations.UI;

public sealed class DeckRangeLinkProbe : IRangeLinkProbe
{
    public ModuleKind Module => ModuleKind.Presentations;

    public string UpdateCommand => "deck.tools.updateLinks";

    public bool HasRangeLinks(object model) =>
        model is Presentation deck && deck.Slides.Any(slide => slide.Elements.OfType<ObjectElement>().Any(element => element.Content is DataTableObject { RangeLink: not null }));
}
