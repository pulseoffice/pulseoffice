using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Lists;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioChoiceList
{
    Task<string?>? Offer(FolioEditor editor, IReadOnlyList<string> choices, string? current, bool acceptsTyped);
}

public sealed class FolioChoiceList(IActiveFolioContext context, ITextCatalog texts) : IFolioChoiceList
{
    private ChoiceListPopup? _open;

    public ChoiceListPopup? Open => _open;

    public Task<string?>? Offer(FolioEditor editor, IReadOnlyList<string> choices, string? current, bool acceptsTyped)
    {
        if ((choices.Count == 0 && !acceptsTyped) || context.Target is not { } target || !ReferenceEquals(target.Editor, editor) || target.CaretPlace() is not { } place) return null;
        _open?.Close();
        var popup = new ChoiceListPopup(new ContainsChoiceListFilter(), texts["ledger.choices.search"], acceptsTyped);
        var answer = new TaskCompletionSource<string?>();
        popup.Show(place.Host, place.Bounds, choices, current, value => answer.TrySetResult(value), () =>
        {
            if (ReferenceEquals(_open, popup)) _open = null;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => answer.TrySetResult(null));
            target.FocusDocument();
        });
        if (!popup.IsOpen) return null;
        _open = popup;
        return answer.Task;
    }
}
