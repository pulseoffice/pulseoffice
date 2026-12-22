using Microsoft.Extensions.Logging;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public static class WorkSessionSettingKeys
{
    public const string Reopen = "general.reopenSession";
    public const string Ask = "ask";
    public const string Always = "always";
    public const string Never = "never";
}

public sealed class WorkSessionSettings : ISettingsProvider
{
    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = WorkSessionSettingKeys.Reopen,
            Kind = SettingKind.Choice,
            DefaultValue = WorkSessionSettingKeys.Ask,
            Category = "general",
            Choices = [new(WorkSessionSettingKeys.Ask), new(WorkSessionSettingKeys.Always), new(WorkSessionSettingKeys.Never)],
            Keywords = ["session", "reopen", "restore", "last documents"],
        },
    ];
}

public enum ReopenAnswer { NotNow, Reopen, Always, Never }

public interface IWorkSessionPrompts
{
    Task<ReopenAnswer> AskReopenAsync(int count, bool afterCrash, CancellationToken ct = default);

    Task<string?> AskNameAsync(IReadOnlyList<string> existing, CancellationToken ct = default);

    Task<string?> PickAsync(IReadOnlyList<WorkSession> sessions, string titleKey, CancellationToken ct = default);
}

public sealed class WorkSessionPrompts(IDialogService dialogs, ITextCatalog texts) : IWorkSessionPrompts
{
    public async Task<ReopenAnswer> AskReopenAsync(int count, bool afterCrash, CancellationToken ct = default)
    {
        var view = new ChoicePromptView(
            texts["session.reopen.question"],
            texts.Format(afterCrash ? "session.reopen.explanation.crash" : "session.reopen.explanation", count),
            [
                new PromptChoice(texts["session.reopen.yes"], ReopenAnswer.Reopen, IsDefault: true),
                new PromptChoice(texts["session.reopen.always"], ReopenAnswer.Always),
                new PromptChoice(texts["session.reopen.never"], ReopenAnswer.Never),
                new PromptChoice(texts["session.reopen.notNow"], ReopenAnswer.NotNow, IsCancel: true),
            ],
            texts);
        var chosen = await dialogs.ShowAsync<object>(view,
            new DialogOptions { TitleKey = "session.reopen.heading", PreferredWidth = 480, CanCancelWithEscape = true }, ct).ConfigureAwait(true);
        return chosen as ReopenAnswer? ?? ReopenAnswer.NotNow;
    }

    public async Task<string?> AskNameAsync(IReadOnlyList<string> existing, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(existing);
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["session.save.explanation"], [new TextField("name", texts["session.save.name"], NextName(existing))], texts),
            new DialogOptions { TitleKey = "command.shell.file.session.save.title" }, ct).ConfigureAwait(true);
        return values is not null && (values["name"] as string)?.Trim() is { Length: > 0 } name ? name : null;
    }

    public async Task<string?> PickAsync(IReadOnlyList<WorkSession> sessions, string titleKey, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        if (sessions.Count == 0) return null;
        var field = new ChoiceField("session", texts["session.pick.name"], [.. sessions.Select(session => session.Name)])
        {
            Descriptions = [.. sessions.Select(session => texts.Format("session.pick.count", session.Paths.Count))],
        };
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["session.pick.explanation"], [field], texts),
            new DialogOptions { TitleKey = titleKey }, ct).ConfigureAwait(true);
        return values?["session"] is int index && index >= 0 && index < sessions.Count ? sessions[index].Name : null;
    }

    private string NextName(IReadOnlyList<string> existing)
    {
        var stem = texts["session.save.stem"];
        var index = 1;
        while (existing.Contains($"{stem} {index}", StringComparer.CurrentCultureIgnoreCase)) index++;
        return $"{stem} {index}";
    }
}

public interface IWorkSessions
{
    IReadOnlyList<WorkSession> Named { get; }

    void RecordLast();

    Task OfferLastAsync(bool startupOpenedFiles, CancellationToken ct = default);

    Task<bool> SaveCurrentAsync(CancellationToken ct = default);

    Task OpenNamedAsync(CancellationToken ct = default);

    Task DeleteNamedAsync(CancellationToken ct = default);
}

public sealed class WorkSessionCoordinator(
    IWorkSessionStore store,
    IOpenDocumentPaths open,
    IDocumentOpenRouter router,
    IRecentFileProbe files,
    IWorkSessionPrompts prompts,
    ISettingsService settings,
    IStatusBarService status,
    ITextCatalog texts,
    IWorkSessionRecorder recorder,
    IDocumentWindowPlacement placement,
    IRunMarker marker,
    ILogger<WorkSessionCoordinator> logger) : IWorkSessions, IQuitListener
{
    private bool _recordedAtQuit;

    public void QuitApproved()
    {
        if (_recordedAtQuit) return;
        _recordedAtQuit = true;
        recorder.Stop();
        RecordLast();
    }

    public IReadOnlyList<WorkSession> Named => store.Named;

    public void RecordLast()
    {
        var windows = open.ByWindow();
        store.RememberLast(windows);
        logger.LogInformation("Work session recorded at exit: {Count} documents in {Windows} windows", windows.Sum(window => window.Count), windows.Count);
    }

    public async Task OfferLastAsync(bool startupOpenedFiles, CancellationToken ct = default)
    {
        try
        {
            await OfferAsync(startupOpenedFiles, ct).ConfigureAwait(true);
        }
        finally
        {
            recorder.Start();
        }
    }

    private async Task OfferAsync(bool startupOpenedFiles, CancellationToken ct)
    {
        var already = open.Current().ToHashSet(StringComparer.Ordinal);
        var windows = store.LastWindows;
        var last = store.Last.Where(files.Exists).Where(path => !already.Contains(path)).ToList();
        if (last.Count == 0 || startupOpenedFiles) return;
        var mode = settings.Get<string>(WorkSessionSettingKeys.Reopen);
        if (mode == WorkSessionSettingKeys.Never) return;
        store.RememberLast([]);
        if (mode != WorkSessionSettingKeys.Always)
        {
            var answer = await prompts.AskReopenAsync(last.Count, marker.PreviousRunCrashed, ct).ConfigureAwait(true);
            if (answer == ReopenAnswer.Always) settings.Set(WorkSessionSettingKeys.Reopen, WorkSessionSettingKeys.Always);
            if (answer == ReopenAnswer.Never) settings.Set(WorkSessionSettingKeys.Reopen, WorkSessionSettingKeys.Never);
            if (answer is ReopenAnswer.NotNow or ReopenAnswer.Never)
            {
                store.RememberLast(windows);
                return;
            }
        }
        await OpenAllAsync(last, ct).ConfigureAwait(true);
        placement.Place(windows);
    }

    public async Task<bool> SaveCurrentAsync(CancellationToken ct = default)
    {
        var paths = open.Current();
        if (paths.Count == 0)
        {
            status.Report(texts["session.save.empty"], NotificationSeverity.Warning);
            return false;
        }
        if (await prompts.AskNameAsync([.. store.Named.Select(session => session.Name)], ct).ConfigureAwait(true) is not { } name) return false;
        store.Save(new WorkSession(name, paths));
        status.Report(texts.Format("session.save.done", name), NotificationSeverity.Success);
        return true;
    }

    public async Task OpenNamedAsync(CancellationToken ct = default)
    {
        var sessions = store.Named;
        if (await prompts.PickAsync(sessions, "command.shell.file.session.open.title", ct).ConfigureAwait(true) is not { } name) return;
        var session = sessions.First(candidate => candidate.Name == name);
        await OpenAllAsync(session.Paths, ct).ConfigureAwait(true);
    }

    public async Task DeleteNamedAsync(CancellationToken ct = default)
    {
        if (await prompts.PickAsync(store.Named, "command.shell.file.session.delete.title", ct).ConfigureAwait(true) is not { } name) return;
        if (store.Delete(name)) status.Report(texts.Format("session.delete.done", name), NotificationSeverity.Success);
    }

    private async Task OpenAllAsync(IReadOnlyList<string> paths, CancellationToken ct)
    {
        var missing = 0;
        foreach (var path in paths)
        {
            ct.ThrowIfCancellationRequested();
            if (!files.Exists(path))
            {
                missing++;
                continue;
            }
            await router.OpenAsync(path, ct).ConfigureAwait(true);
        }
        if (missing > 0) status.Report(texts.Format("session.open.missing", missing), NotificationSeverity.Warning);
    }
}
