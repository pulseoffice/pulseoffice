using PulseOffice.Localization;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioPendingLayoutNotice
{
    string? Caption(FolioEditor editor);
}

public sealed class FolioPendingLayoutNotice(ITextCatalog texts) : IFolioPendingLayoutNotice
{
    public string? Caption(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        return editor.Progressive is { IsPending: true } pending
            ? texts.Format("folio.layoutPending.notice", Math.Max(pending.PagesSoFar, editor.Layout.Pages.Count))
            : null;
    }
}
