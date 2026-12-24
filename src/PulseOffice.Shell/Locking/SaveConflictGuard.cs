using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public enum SaveConflictAnswer { Proceed, SaveElsewhere, Reload, Cancel }

public interface ISaveConflictGuard
{
    Task<SaveConflictAnswer> AskAsync(OpenDocument document, string path, CancellationToken ct = default);

    Task<SaveConflictAnswer> AskEditAsync(OpenDocument document, CancellationToken ct = default);
}

public sealed class SaveConflictGuard(
    IDocumentLocks locks, IFileStamps stamps, IDialogService dialogs, IUnattendedOpening unattended, IStatusBarService status,
    ILockHolderTexts holders, IHostSystem host, ITextCatalog texts) : ISaveConflictGuard
{
    private readonly CanonicalPaths _canonical = new();

    public async Task<SaveConflictAnswer> AskAsync(OpenDocument document, string path, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (locks.Obstacle(document, path) is { } holder)
        {
            var answer = await AskHeldAsync(path, holder, "save.held", ct).ConfigureAwait(true);
            if (answer != SaveConflictAnswer.Proceed) return answer;
            locks.Accept(document, path, holder);
        }

        if (document.Stamp is not { } known || !IsOwnFile(document, path) || !await stamps.ChangedAsync(path, known, ct).ConfigureAwait(true))
            return SaveConflictAnswer.Proceed;

        return await AskChangedAsync(path, ct).ConfigureAwait(true);
    }

    public async Task<SaveConflictAnswer> AskEditAsync(OpenDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (document.Path is not { Length: > 0 } path || locks.Obstacle(document, path) is not { } holder) return SaveConflictAnswer.Proceed;

        var answer = await AskHeldAsync(path, holder, "edit.held", ct).ConfigureAwait(true);
        if (answer == SaveConflictAnswer.Proceed) locks.Accept(document, path, holder);
        return answer;
    }

    private bool IsOwnFile(OpenDocument document, string path) =>
        document.Path is { Length: > 0 } own && string.Equals(_canonical.Of(own), _canonical.Of(path), host.PathComparison);

    private Task<SaveConflictAnswer> AskHeldAsync(string path, ShareClaim holder, string key, CancellationToken ct)
    {
        var question = texts.Format($"{key}.question", Path.GetFileName(path), holders.Name(holder));
        return ShowAsync(question, holder.PossiblyOf is { } other ? texts.Format("lock.perhaps.explanation", other) : texts[$"{key}.explanation"], "save.held.heading",
        [
            new PromptChoice(texts["save.conflict.elsewhere"], SaveConflictAnswer.SaveElsewhere, IsDefault: true) { Description = texts["save.conflict.elsewhere.description"] },
            new PromptChoice(texts[$"{key}.proceed"], SaveConflictAnswer.Proceed) { Description = texts[$"{key}.proceed.description"] },
        ], ct);
    }

    private Task<SaveConflictAnswer> AskChangedAsync(string path, CancellationToken ct) =>
        ShowAsync(texts.Format("save.changed.question", Path.GetFileName(path)), texts["save.changed.explanation"], "save.changed.heading",
        [
            new PromptChoice(texts["save.conflict.elsewhere"], SaveConflictAnswer.SaveElsewhere, IsDefault: true) { Description = texts["save.conflict.elsewhere.description"] },
            new PromptChoice(texts["save.changed.overwrite"], SaveConflictAnswer.Proceed) { Description = texts["save.changed.overwrite.description"] },
            new PromptChoice(texts["save.changed.reload"], SaveConflictAnswer.Reload) { Description = texts["save.changed.reload.description"] },
        ], ct);

    private async Task<SaveConflictAnswer> ShowAsync(string question, string explanation, string headingKey, IReadOnlyList<PromptChoice> choices, CancellationToken ct)
    {
        if (unattended.IsActive)
        {
            status.Report(question, NotificationSeverity.Error);
            return SaveConflictAnswer.Cancel;
        }

        var view = new ChoicePromptView(question, explanation, [.. choices, new PromptChoice(texts["close.cancel"], SaveConflictAnswer.Cancel, IsCancel: true)], texts);
        return await dialogs.ShowAsync<object>(view, new DialogOptions { TitleKey = headingKey, PreferredWidth = 520, CanCancelWithEscape = true }, ct)
            .ConfigureAwait(true) is SaveConflictAnswer answer ? answer : SaveConflictAnswer.Cancel;
    }
}
