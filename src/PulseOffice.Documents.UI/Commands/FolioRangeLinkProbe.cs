using PulseOffice.Documents.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioRangeLinkProbe(ITableRangeLinks tables) : IRangeLinkProbe
{
    public ModuleKind Module => ModuleKind.Documents;

    public string UpdateCommand => "folio.tools.updateLinks";

    public bool HasRangeLinks(object model) => model is TextDocument document && tables.Linked(document).Count > 0;
}
