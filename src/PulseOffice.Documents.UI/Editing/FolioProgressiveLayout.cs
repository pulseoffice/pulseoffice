using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Tree;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioProgressiveLayout
{
    bool IsPending { get; }

    int PagesSoFar { get; }

    Task<DocumentLayout> Completed { get; }

    event EventHandler? Advanced;

    void Cancel();
}

public sealed class FolioProgressiveLayout : IFolioProgressiveLayout, IPaginationObserver
{
    private const int ReportEvery = 10;

    private readonly CancellationTokenSource _cancel = new();
    private volatile int _pages;

    public FolioProgressiveLayout(Func<IPaginationObserver, DocumentLayout> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        Completed = Task.Run(() => run(this), _cancel.Token);
    }

    public bool IsPending => !Completed.IsCompleted;

    public int PagesSoFar => _pages;

    public Task<DocumentLayout> Completed { get; }

    public event EventHandler? Advanced;

    public void Cancel() => _cancel.Cancel();

    void IPaginationObserver.Advanced(int flowIndex, int flowCount) => _cancel.Token.ThrowIfCancellationRequested();

    void IPaginationObserver.Paged(int pages)
    {
        _pages = Math.Max(_pages, pages);
        if (pages % ReportEvery == 0) Advanced?.Invoke(this, EventArgs.Empty);
    }
}

public interface IFolioProgressivePlan
{
    TextDocument? Head(TextDocument document);
}

public sealed class FolioProgressivePlan : IFolioProgressivePlan
{
    public const int Threshold = 400;
    public const int HeadBlocks = 120;

    public TextDocument? Head(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Body.Count < Threshold) return null;
        var head = document.Clone();
        head.Body.Replace([.. head.Body.Blocks.Take(HeadBlocks)]);
        return head;
    }
}
