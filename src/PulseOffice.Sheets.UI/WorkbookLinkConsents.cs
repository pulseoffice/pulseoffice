using PulseOffice.Document.Embedding;
using PulseOffice.Shell;

namespace PulseOffice.Sheets.UI;

public interface IWorkbookLinkConsents
{
    bool Holds(string? documentPath, IEnumerable<string> targets);

    void Grant(string? documentPath, IEnumerable<string> targets);
}

public sealed class WorkbookLinkConsents(IRangeLinkConsents ranges) : IWorkbookLinkConsents
{
    private const string Whole = "*";

    public bool Holds(string? documentPath, IEnumerable<string> targets) =>
        documentPath is { Length: > 0 } && targets.All(target => ranges.Holds(documentPath, Link(target)));

    public void Grant(string? documentPath, IEnumerable<string> targets)
    {
        if (documentPath is { Length: > 0 }) ranges.Grant(documentPath, targets.Select(Link));
    }

    private SheetRangeLink Link(string target) => new(target, Whole, Whole);
}
