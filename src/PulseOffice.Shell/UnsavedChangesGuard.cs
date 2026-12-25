using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum CloseDecision { Save, Discard, Cancel, SaveAll, DiscardAll }

public interface IDocumentSaver
{
    bool CanSave(OpenDocument document);

    Task<bool> SaveAsync(OpenDocument document, CancellationToken ct = default);
}

public interface IUnsavedChangesGuard
{
    bool HasUnsaved { get; }

    Task<bool> ConfirmCloseAsync(IReadOnlyList<OpenDocument> documents, CancellationToken ct = default);

    Task<bool> ConfirmCloseAllAsync(CancellationToken ct = default);

    bool HasPendingWork => false;

    Task<bool> ConfirmPendingWorkAsync(CancellationToken ct = default) => Task.FromResult(true);

    bool HasPendingWorkIn(object window) => HasPendingWork;

    Task<bool> ConfirmPendingWorkInAsync(object window, CancellationToken ct = default) => ConfirmPendingWorkAsync(ct);

    Task<bool> ConfirmReloadAsync(OpenDocument document, CancellationToken ct = default) =>
        ConfirmCloseAsync([document], ct);
}

public sealed class UnsavedChangesGuard(
    IDocumentWorkspace workspace,
    IEnumerable<IDocumentSaver> savers,
    IDialogService dialogs,
    ITextCatalog texts,
    IUnsavedWorkRegistry? work = null) : IUnsavedChangesGuard
{
    public bool HasUnsaved
    {
        get
        {
            if (work?.Pending.Count > 0) return true;
            foreach (var document in workspace.Documents) document.CommitPendingEdits();
            return workspace.Documents.Any(document => document.IsModified);
        }
    }

    public async Task<bool> ConfirmCloseAllAsync(CancellationToken ct = default) =>
        await ConfirmPendingWorkAsync(ct).ConfigureAwait(true)
        && await ConfirmCloseAsync(workspace.Documents, ct).ConfigureAwait(true);

    public bool HasPendingWork => work?.Pending.Count > 0;

    public bool HasPendingWorkIn(object window) => work?.PendingIn(window).Count > 0;

    public Task<bool> ConfirmPendingWorkAsync(CancellationToken ct = default) =>
        ResolveAsync(work?.Pending ?? [], ct);

    public Task<bool> ConfirmPendingWorkInAsync(object window, CancellationToken ct = default) =>
        ResolveAsync(work?.PendingIn(window) ?? [], ct);

    private async Task<bool> ResolveAsync(IReadOnlyList<IUnsavedWork> pendingWork, CancellationToken ct)
    {
        foreach (var pending in pendingWork)
        {
            ct.ThrowIfCancellationRequested();
            if (!await pending.ResolveUnsavedWorkAsync().ConfigureAwait(true)) return false;
        }
        return true;
    }

    public async Task<bool> ConfirmReloadAsync(OpenDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        document.CommitPendingEdits();
        if (!document.IsModified) return true;

        var view = new ChoicePromptView(
            texts.Format("reload.unsaved.question", document.Title),
            texts["reload.unsaved.explanation"],
            [
                new PromptChoice(texts["reload.unsaved.reload"], true),
                new PromptChoice(texts["close.cancel"], false, IsDefault: true, IsCancel: true),
            ],
            texts);

        var chosen = await dialogs.ShowAsync<object>(
            view,
            new DialogOptions { TitleKey = "reload.unsaved.heading", PreferredWidth = 480, CanCancelWithEscape = true },
            ct).ConfigureAwait(true);

        return chosen is true;
    }

    public async Task<bool> ConfirmCloseAsync(
        IReadOnlyList<OpenDocument> documents, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(documents);

        foreach (var document in documents) document.CommitPendingEdits();
        var modified = documents
            .Where(document => document.IsModified && !KeptByAnotherView(document, documents))
            .DistinctBy<OpenDocument, object>(document => document.History, ReferenceEqualityComparer.Instance)
            .ToList();

        var bound = modified.Where(document => document.IsHostBound && Saver(document) is not null).ToList();
        if (bound.Count > 0 && !await SaveAllAsync(bound, ct).ConfigureAwait(true)) return false;
        modified = [.. modified.Except(bound)];

        if (modified.Count == 0) return true;

        var toSave = new List<OpenDocument>();
        for (var index = 0; index < modified.Count; index++)
        {
            var document = modified[index];
            var remaining = modified.Skip(index).ToList();
            var decision = await AskAsync(document, remaining, ct).ConfigureAwait(true);

            switch (decision)
            {
                case CloseDecision.Cancel:
                    return false;
                case CloseDecision.DiscardAll:
                    return await SaveAllAsync(toSave, ct).ConfigureAwait(true);
                case CloseDecision.SaveAll:
                    toSave.AddRange(remaining.Where(item => Saver(item) is not null));
                    return await SaveAllAsync(toSave, ct).ConfigureAwait(true);
                case CloseDecision.Save:
                    if (Saver(document) is null) return false;
                    toSave.Add(document);
                    break;
            }
        }

        return await SaveAllAsync(toSave, ct).ConfigureAwait(true);
    }

    private async Task<bool> SaveAllAsync(IReadOnlyList<OpenDocument> documents, CancellationToken ct)
    {
        foreach (var document in documents)
        {
            if (Saver(document) is not { } saver) return false;

            if (!await saver.SaveAsync(document, ct).ConfigureAwait(true)) return false;
            if (document.IsModified) return false;
        }

        return true;
    }

    private bool KeptByAnotherView(OpenDocument document, IReadOnlyList<OpenDocument> closing) =>
        workspace.Documents.Any(other =>
            !ReferenceEquals(other, document)
            && ReferenceEquals(other.History, document.History)
            && !closing.Contains(other));

    private IDocumentSaver? Saver(OpenDocument document) =>
        savers.FirstOrDefault(saver => saver.CanSave(document));

    private IReadOnlyList<PromptChoice> Choices(bool savable, bool several, bool othersSavable)
    {
        var choices = new List<PromptChoice>();
        if (savable) choices.Add(new PromptChoice(texts["close.save"], CloseDecision.Save, IsDefault: true));
        choices.Add(new PromptChoice(texts["close.discard"], CloseDecision.Discard, IsDefault: !savable));
        if (several && (savable || othersSavable)) choices.Add(new PromptChoice(texts["close.saveAll"], CloseDecision.SaveAll));
        if (several) choices.Add(new PromptChoice(texts["close.discardAll"], CloseDecision.DiscardAll));
        choices.Add(new PromptChoice(texts["close.cancel"], CloseDecision.Cancel, IsCancel: true));
        return choices;
    }

    private async Task<CloseDecision> AskAsync(
        OpenDocument document, IReadOnlyList<OpenDocument> remaining, CancellationToken ct)
    {
        var savable = Saver(document) is not null;
        var several = remaining.Count > 1;
        var others = remaining.Skip(1).ToList();

        var view = new ChoicePromptView(
            others.Count switch
            {
                0 => texts.Format("close.unsaved.single", document.Title),
                1 => texts.Format("close.unsaved.oneOfTwo", document.Title),
                _ => texts.Format("close.unsaved.oneOfMany", document.Title, others.Count),
            },
            texts[savable ? "close.unsaved.explanation" : "close.unsaved.unsavable"],
            Choices(savable, several, others.Any(item => Saver(item) is not null)),
            texts);

        var chosen = await dialogs.ShowAsync<object>(
            view,
            new DialogOptions
            {
                TitleKey = "close.unsaved.heading",
                PreferredWidth = 520,
                CanCancelWithEscape = true,
            },
            ct).ConfigureAwait(true);

        return chosen as CloseDecision? ?? CloseDecision.Cancel;
    }
}
