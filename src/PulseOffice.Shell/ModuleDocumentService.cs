using Microsoft.Extensions.Logging;
using PulseOffice.Formats;
using PulseOffice.Formats.Intake;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Loading;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Typography.Embedding;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IModuleWriter<in TModel>
{
    FidelityReport CheckFidelity(TModel model);

    OperationResult<bool> Write(TModel model, Stream stream);
}

public sealed class DelegatingModuleWriter<TModel>(
    Func<TModel, FidelityReport> fidelity,
    Func<TModel, Stream, OperationResult<bool>> write) : IModuleWriter<TModel>
{
    public FidelityReport CheckFidelity(TModel model) => fidelity(model);

    public OperationResult<bool> Write(TModel model, Stream stream) => write(model, stream);
}

public interface IModuleFormats<TModel>
    where TModel : class
{
    IReadOnlyList<FileFilter> ReadableFilters { get; }

    IReadOnlyList<FileFilter> WritableFilters { get; }

    string NativeExtension { get; }

    string InterchangeExtension { get; }

    bool CanRead(string path);

    IModuleWriter<TModel>? WriterFor(string path);

    IModuleWriter<TModel>? NativeWriter { get; }

    OperationResult<TModel> Read(string path, Stream stream);
}

public sealed record DocumentServiceContext(
    IFileDialogService Dialogs,
    IAtomicFileWriter Files,
    IDocumentBuffer Buffers,
    IDocumentWorkspace Workspace,
    IStatusBarService Status,
    ITextCatalog Texts,
    IDiagnosticTexts DiagnosticTexts,
    IRecentDocuments Recent,
    ISignedSaveGuard SignedSave,
    ISaveConflictGuard Conflicts,
    IFileStamps Stamps,
    IUnencryptedSaveGuard UnencryptedSave,
    IDocumentFontEmbedder FontEmbedder,
    IDocumentPasswordGate Passwords,
    IInterfaceLock Lock,
    PulseOffice.Foundation.Identity.IUserIdentity Identity,
    IFileErrorTexts FileErrors,
    ISaveFormatPrompt FormatPrompt,
    IDefaultSaveFormat DefaultFormat,
    IFileWriteAccess WriteAccess,
    IOpenFileHolders Holders,
    IUnattendedOpening Unattended,
    IDocumentLoadIndicator LoadIndicator,
    ILanguageResourcesPreload LanguageResources,
    IFileChooserFilters Choosers,
    ILogger<DocumentServiceContext> Log);

public abstract class ModuleDocumentService<TModel>(IModuleFormats<TModel> formats, DocumentServiceContext context)
    : IWorkspaceOpener, IDocumentFileService
    where TModel : class
{
    public abstract ModuleKind Module { get; }

    protected PulseOffice.Foundation.Identity.IUserIdentity Identity => context.Identity;

    public IReadOnlyList<FileFilter> ReadableFilters => formats.ReadableFilters;

    public IReadOnlyList<FileFilter> ChooserFilters => context.Choosers.WithAllSupported(formats.ReadableFilters);

    public bool Handles(string path) => formats.CanRead(path);

    protected abstract OpenDocument CreateDocument(TModel model, string name);

    protected abstract Action Stamp(TModel model, string fileName);

    protected virtual void Opened(TModel model, string path)
    {
    }

    public async Task<TModel?> ReadAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            using var session = context.LoadIndicator.Begin(Path.GetFileName(path), ct);
            return (await DecodeFileAsync(_ => Task.FromResult(OpenShared(path)), path, Path.GetFileName(path), session).ConfigureAwait(true))?.Result.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Status.Report(context.FileErrors.Describe(ex, path, FileOperation.Open), NotificationSeverity.Error);
            return null;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<bool> OpenAsNewAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var opened = false;
        await RunLoadAsync(path, Path.GetFileName(path), ct, async session =>
        {
            if (await DecodeFileAsync(_ => Task.FromResult(OpenShared(path)), path, Path.GetFileName(path), session).ConfigureAwait(true) is not { } decoded) return;
            var model = decoded.Result.Value!;
            Opened(model, path);
            var title = Path.GetFileNameWithoutExtension(path);
            var present = await PrepareAsync(model, title, session).ConfigureAwait(true);
            session.Report(new DocumentLoadProgress(DocumentLoadStage.Presenting, DocumentLoadProgress.Unknown));
            session.Present(present(title));
            Loaded(model);
            opened = true;
        }).ConfigureAwait(true);
        return opened;
    }

    public async Task OpenAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (!File.Exists(path))
        {
            context.Status.Report(context.Texts.Format("status.recent.missing", Path.GetFileName(path)), NotificationSeverity.Warning);
            return;
        }

        await OpenStreamAsync(_ => Task.FromResult(OpenShared(path)), path, Path.GetFileName(path), ct).ConfigureAwait(true);
    }

    public async Task OpenAsync(CancellationToken ct = default)
    {
        var file = await context.Dialogs.OpenDocumentAsync(context.Texts["dialog.open.title"], ChooserFilters, ct).ConfigureAwait(true);
        if (file is null) return;

        await using (file.ConfigureAwait(true))
            await OpenStreamAsync(file.OpenRead, file.Path, file.Name, ct).ConfigureAwait(true);
    }

    public async Task SaveAsync(OpenDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.CommitPendingEdits();

        if (document.Path is null || formats.WriterFor(document.Path) is not { } writer)
        {
            await SaveAsAsync(document, ct).ConfigureAwait(true);
            return;
        }

        if (document.Model is not TModel model) return;

        switch (await context.FormatPrompt.AskAsync(document.Path, AsKept(writer, document.Path).CheckFidelity(model), ct).ConfigureAwait(true))
        {
            case SaveFormatChoice.Cancel:
                return;
            case SaveFormatChoice.UseNative:
                await SaveAsAsync(document, formats.NativeExtension, "dialog.save.title", ct).ConfigureAwait(true);
                return;
        }

        var target = document.Path;
        if (File.Exists(target) && context.WriteAccess.Blocker(target) is var blocker and (FileWriteBlock.NotWritable or FileWriteBlock.FolderNotWritable))
        {
            context.Status.Report(blocker == FileWriteBlock.FolderNotWritable
                ? context.Texts.Format("file.error.save.denied", Path.GetFileName(target), Path.GetDirectoryName(target))
                : context.Texts.Format("file.error.save.protected", Path.GetFileName(target)), NotificationSeverity.Warning);
            if (!context.Unattended.IsActive) await SaveAsAsync(document, ct).ConfigureAwait(true);
            return;
        }

        switch (await context.Conflicts.AskAsync(document, target, ct).ConfigureAwait(true))
        {
            case SaveConflictAnswer.Cancel:
                return;
            case SaveConflictAnswer.SaveElsewhere:
                await SaveAsAsync(document, ct).ConfigureAwait(true);
                return;
            case SaveConflictAnswer.Reload:
                await ReloadAsync(document, target, ct).ConfigureAwait(true);
                return;
        }

        if (!await context.SignedSave.ConfirmOverwriteAsync(target, ct).ConfigureAwait(true)) return;
        if (await ConfigureWriterAsync(writer, target, false, ct).ConfigureAwait(true) is not { } configured) return;

        await GuardedAsync(target, () => WriteAndReportAsync(configured, model, buffer => context.Files.ReplaceAsync(target, buffer, ct), document, target, Path.GetFileName(target), ct)).ConfigureAwait(true);
    }

    public Task SaveAsAsync(OpenDocument document, CancellationToken ct = default) =>
        SaveAsAsync(document, CurrentExtension(document), "dialog.save.title", ct);

    public Task SaveInterchangeAsync(OpenDocument document, CancellationToken ct = default) =>
        SaveAsAsync(document, formats.InterchangeExtension, "dialog.save.interchange.title", ct);

    public Task<bool> SaveCopyAsync(OpenDocument document, CancellationToken ct = default) =>
        SaveAsAsync(document, CurrentExtension(document), "dialog.save.copy.title", ct, adopt: false);

    public Task<bool> SaveAsNativeAsync(OpenDocument document, CancellationToken ct = default) =>
        SaveAsAsync(document, formats.NativeExtension, "dialog.save.title", ct);

    private string CurrentExtension(OpenDocument? document) =>
        document?.Path is { Length: > 0 } path && formats.WriterFor(path) is not null && Path.GetExtension(path) is { Length: > 1 } extension
            ? extension.ToLowerInvariant()
            : document?.SuggestedExtension is { } suggested && formats.WriterFor("file" + suggested) is not null ? suggested
            : DefaultExtension;

    private string DefaultExtension => context.DefaultFormat.PrefersOfficeOpenXml ? formats.InterchangeExtension : formats.NativeExtension;

    private async Task<bool> SaveAsAsync(OpenDocument document, string extension, string titleKey, CancellationToken ct, bool adopt = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.CommitPendingEdits();
        if (document.Model is not TModel model) return false;

        var filters = formats.WritableFilters
            .OrderByDescending(filter => filter.Extensions.Any(candidate => Matches(candidate, extension)))
            .ToList();
        var file = await context.Dialogs.SaveFileAsync(
            new SaveFileRequest(context.Texts[titleKey], Path.GetFileNameWithoutExtension(document.Title) + extension, filters) { OwnPath = document.Path },
            ct).ConfigureAwait(true);

        if (file is null) return false;

        await using (file.ConfigureAwait(true))
        {
            var writer = formats.WriterFor(file.Path) ?? (Path.HasExtension(file.Path) ? null : formats.NativeWriter);
            if (writer is null)
            {
                context.Status.Report(context.Texts.Format("status.save.unknownFormat", file.Name), NotificationSeverity.Error);
                return false;
            }
            switch (await context.Conflicts.AskAsync(document, file.Path, ct).ConfigureAwait(true))
            {
                case SaveConflictAnswer.Cancel:
                    return false;
                case SaveConflictAnswer.SaveElsewhere:
                    return await SaveAsAsync(document, extension, titleKey, ct, adopt).ConfigureAwait(true);
                case SaveConflictAnswer.Reload:
                    await ReloadAsync(document, file.Path, ct).ConfigureAwait(true);
                    return false;
            }

            if (!await context.SignedSave.ConfirmOverwriteAsync(file.Path, ct).ConfigureAwait(true)) return false;
            if (await ConfigureWriterAsync(writer, file.Path, !context.Unattended.IsActive, ct).ConfigureAwait(true) is not { } configured) return false;

            return await GuardedAsync(file.Path, () => WriteAndReportAsync(configured, model, buffer => context.Files.WriteAsync(file, buffer, ct), document, file.Path, file.Name, ct, adopt)).ConfigureAwait(true);
        }
    }

    private bool Matches(string candidate, string extension) =>
        string.Equals(candidate.TrimStart('*', '.'), extension.TrimStart('.'), StringComparison.OrdinalIgnoreCase);

    public async Task<bool> SaveToAsync(OpenDocument document, string path, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(path);
        document.CommitPendingEdits();
        if (document.Model is not TModel model) return false;
        var writer = formats.WriterFor(path) ?? (Path.HasExtension(path) ? null : formats.NativeWriter);
        if (writer is null)
        {
            context.Status.Report(context.Texts.Format("status.save.unknownFormat", Path.GetFileName(path)), NotificationSeverity.Error);
            return false;
        }
        if (context.Holders.HolderOf(path, document.Path) is { } holder)
        {
            context.Status.Report(context.Texts.Format("save.target.open.question", Path.GetFileName(path), holder), NotificationSeverity.Error);
            return false;
        }
        if (await context.Conflicts.AskAsync(document, path, ct).ConfigureAwait(true) != SaveConflictAnswer.Proceed) return false;
        if (!await context.SignedSave.ConfirmOverwriteAsync(path, ct).ConfigureAwait(true)) return false;
        if (await ConfigureWriterAsync(writer, path, false, ct).ConfigureAwait(true) is not { } configured) return false;

        await GuardedAsync(path, () => WriteAndReportAsync(configured, model, buffer => context.Files.ReplaceAsync(path, buffer, ct), document, path, Path.GetFileName(path), ct)).ConfigureAwait(true);
        return string.Equals(document.Path, path, StringComparison.Ordinal) && !document.IsModified;
    }

    private async Task ReloadAsync(OpenDocument stale, string path, CancellationToken ct)
    {
        var before = context.Workspace.Documents.ToHashSet();
        var position = context.Workspace.Documents.ToList().IndexOf(stale);
        await OpenStreamAsync(_ => Task.FromResult(OpenShared(path)), path, Path.GetFileName(path), ct).ConfigureAwait(true);
        if (context.Workspace.Documents.FirstOrDefault(document => !document.IsLoading && !before.Contains(document)
                && string.Equals(document.Path, path, StringComparison.Ordinal)) is not { } reloaded) return;

        foreach (var window in context.Workspace.Documents.Where(document => ReferenceEquals(document.History, stale.History)).ToList())
            context.Workspace.Close(window);
        if (position >= 0) context.Workspace.Move(reloaded, position);
    }

    private Task OpenStreamAsync(Func<CancellationToken, Task<Stream>> open, string path, string name, CancellationToken ct) =>
        RunLoadAsync(path, name, ct, session => LoadAsync(open, path, name, session));

    private async Task RunLoadAsync(string path, string name, CancellationToken ct, Func<IDocumentOpenSession, Task> load)
    {
        using var session = context.LoadIndicator.BeginOpen(Module, name, path, ct);
        try
        {
            await load(session).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (session.Token.IsCancellationRequested)
        {
            context.Log.LogInformation("Opening {Document} cancelled during {Stage}", name, session.Current.Stage);
            context.Status.Report(context.Texts.Format("status.open.cancelled", name), NotificationSeverity.Info);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Log.LogWarning(ex, "Could not open {Document}", name);
            context.Status.Report(context.FileErrors.Describe(ex, path, FileOperation.Open), NotificationSeverity.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            context.Log.LogError(ex, "Could not open {Document}", name);
            context.Status.Report(context.Texts.Format("status.open.failed", name), NotificationSeverity.Error);
        }
    }

    private async Task<Decoded?> DecodeFileAsync(Func<CancellationToken, Task<Stream>> open, string path, string name, IDocumentLoadSession session)
    {
        var written = context.Stamps.WrittenAt(path);
        if (await BufferAsync(open, name, session).ConfigureAwait(true) is not { } buffer) return null;
        using (buffer)
        {
            var stamp = written is { } moment ? await Task.Run(() => context.Stamps.Of(moment, buffer)).ConfigureAwait(true) : null;
            return await DecodeAsync(buffer, path, name, session).ConfigureAwait(true) is { } decoded ? decoded with { Stamp = stamp } : null;
        }
    }

    private async Task<MemoryStream?> BufferAsync(Func<CancellationToken, Task<Stream>> open, string name, IDocumentLoadSession session)
    {
        var ct = session.Token;
        await using var stream = await open(ct).ConfigureAwait(true);
        var length = stream.CanSeek ? stream.Length - stream.Position : 0;
        await using var counted = new ProgressReportingStream(stream, length, session.Stage(DocumentLoadStage.Reading), ct);
        var buffered = await context.Buffers.ReadAsync(counted, ct).ConfigureAwait(true);
        if (buffered.Value is null) FailOpen(name, buffered.Diagnostics);
        return buffered.Value;
    }

    private static Stream OpenShared(string path) =>
        new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private sealed record Decoded(OperationResult<TModel> Result, PulseOffice.Formats.Packaging.Encryption.OdfProtection? Protection)
    {
        public FileStamp? Stamp { get; init; }
    }

    private async Task<Decoded?> DecodeAsync(MemoryStream buffer, string path, string name, IDocumentLoadSession session)
    {
        var ct = session.Token;
        var (outcome, unlocked) = await context.Passwords.UnlockAsync(buffer, name, Module, ct).ConfigureAwait(true);
        if (outcome == UnlockOutcome.Cancelled) return null;
        if (outcome == UnlockOutcome.Unsupported || unlocked is null)
        {
            context.Log.LogWarning("Could not open {Document}: unsupported or failed decryption", name);
            context.Status.Report(context.Texts.Format("status.open.failed", context.Texts["password.unsupported"]), NotificationSeverity.Error);
            return null;
        }

        using var package = ReferenceEquals(unlocked.Package, buffer) ? null : unlocked.Package;
        var content = unlocked.Package;
        if (await ReaderAsync(path, content, ct).ConfigureAwait(true) is not { } read) return null;
        var parsing = session.Stage(DocumentLoadStage.Parsing);
        var length = content.CanSeek ? content.Length : 0;
        var result = await Task.Run(() =>
        {
            using var counted = new ProgressReportingStream(content, length, parsing, ct);
            return read(counted);
        }, ct).ConfigureAwait(true);
        ct.ThrowIfCancellationRequested();
        if (!result.Succeeded || result.Value is null)
        {
            FailOpen(name, result.Diagnostics);
            return null;
        }

        return new Decoded(result, unlocked.Protection);
    }

    private async Task<Func<string, OpenDocument>> PrepareAsync(TModel model, string name, IDocumentLoadSession session)
    {
        var ct = session.Token;
        session.Report(new DocumentLoadProgress(DocumentLoadStage.Preparing, DocumentLoadProgress.Unknown));
        var progress = session.Stage(DocumentLoadStage.Preparing);
        var present = await Task.Run(() =>
        {
            context.LanguageResources.Preload(LanguageOf(model));
            return Prepare(model, name, progress, ct);
        }, ct).ConfigureAwait(true);
        ct.ThrowIfCancellationRequested();
        return present;
    }

    protected virtual string? LanguageOf(TModel model) => null;

    protected virtual Func<string, OpenDocument> Prepare(TModel model, string name, IProgress<double> progress, CancellationToken ct) => title => CreateDocument(model, title);

    private async Task LoadAsync(Func<CancellationToken, Task<Stream>> open, string path, string name, IDocumentOpenSession session)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        if (await DecodeFileAsync(open, path, name, session).ConfigureAwait(true) is not { } decoded) return;
        var decodedAt = clock.ElapsedMilliseconds;
        var result = decoded.Result;
        var model = result.Value!;

        Opened(model, path);
        var present = await PrepareAsync(model, name, session).ConfigureAwait(true);
        var preparedAt = clock.ElapsedMilliseconds;
        session.Report(new DocumentLoadProgress(DocumentLoadStage.Presenting, DocumentLoadProgress.Unknown));
        var document = present(name);
        document.Protection = decoded.Protection;
        document.Stamp = decoded.Stamp;
        document.MarkSaved(path, name);
        session.Present(document);
        context.Recent.Remember(path, name);
        context.Log.LogInformation(
            "Opened {Document}: read and parsed in {Decode} ms, prepared off the interface thread in {Prepare} ms, presented in {Present} ms",
            name, decodedAt, preparedAt - decodedAt, clock.ElapsedMilliseconds - preparedAt);

        ReportOpened(name, result.HasWarnings ? result.Diagnostics : []);
        Loaded(model);
    }

    protected virtual Task<IModuleWriter<TModel>?> ConfigureWriterAsync(IModuleWriter<TModel> writer, string path, bool ask, CancellationToken ct) =>
        Task.FromResult<IModuleWriter<TModel>?>(writer);

    protected virtual IModuleWriter<TModel> AsKept(IModuleWriter<TModel> writer, string path) => writer;

    protected virtual void Loaded(TModel model)
    {
    }

    protected virtual Task<Func<Stream, OperationResult<TModel>>?> ReaderAsync(string path, Stream content, CancellationToken ct) =>
        Task.FromResult<Func<Stream, OperationResult<TModel>>?>(stream => formats.Read(path, stream));

    protected IStatusBarService Status => context.Status;

    protected ITextCatalog Texts => context.Texts;

    private async Task<bool> WriteAndReportAsync(
        IModuleWriter<TModel> writer, TModel model, Func<MemoryStream, Task> commit,
        OpenDocument document, string path, string fileName, CancellationToken ct, bool adopt = true)
    {
        document.PrepareSave();
        var unstamp = Stamp(model, fileName);
        var kept = false;
        try
        {
            kept = await WriteStampedAsync(writer, model, commit, document, path, fileName, ct, adopt).ConfigureAwait(true);
            return kept;
        }
        finally
        {
            if (!kept || !adopt) unstamp();
        }
    }

    private async Task<bool> WriteStampedAsync(
        IModuleWriter<TModel> writer, TModel model, Func<MemoryStream, Task> commit,
        OpenDocument document, string path, string fileName, CancellationToken ct, bool adopt)
    {
        var point = document.CapturePoint();
        var fonts = await context.FontEmbedder.PrepareAsync(model).ConfigureAwait(true);
        using var buffer = new MemoryStream();
        var activity = context.Status.BeginActivity(context.Texts.Format("status.saving", fileName));
        activity.Progress = -1;
        FidelityReport fidelity;
        OperationResult<bool> result;
        using (context.Lock.Acquire())
        {
            try
            {
                (fidelity, result) = await Task.Run(() => (writer.CheckFidelity(model), writer.Write(model, buffer))).ConfigureAwait(true);
            }
            finally
            {
                context.Status.EndActivity(activity);
            }
        }

        if (!result.Succeeded)
        {
            Fail("status.save.failed", result.Diagnostics);
            return false;
        }

        if (document.Protection is { } protection && !context.Passwords.CanProtect(buffer, protection))
        {
            switch (await context.UnencryptedSave.AskSaveAsync(document, path, ct).ConfigureAwait(true))
            {
                case UnencryptedSaveAnswer.Cancel:
                    return false;
                case UnencryptedSaveAnswer.UseOpenDocument:
                    return await SaveAsAsync(document, formats.NativeExtension, "dialog.save.title", ct, adopt).ConfigureAwait(true);
            }
        }

        FileStamp? written = null;
        var protectedAsAsked = await context.Passwords.CommitAsync(buffer, document.Protection, async package =>
        {
            written = await Task.Run(() => context.Stamps.Of(default, package)).ConfigureAwait(false);
            await commit(package).ConfigureAwait(false);
        }).ConfigureAwait(true);
        var moved = !string.Equals(document.Path, path, StringComparison.Ordinal);
        if (adopt || !moved) document.Stamp = context.Stamps.WrittenAt(path) is { } moment && written is not null ? written with { WrittenUtc = moment } : null;
        if (adopt)
        {
            document.MarkSaved(path, fileName, point);
            if (moved) document.IsReadOnly = false;
            if (fidelity.Losses.Any(loss => loss.DestroysContent)) document.MarkModified();
        }
        context.Recent.Remember(path, fileName);
        if (!protectedAsAsked)
        {
            context.Status.Report(new Notification(context.Texts.Format("status.save.passwordOdfOnly", fileName), NotificationSeverity.Warning) { Succeeded = true });
            return true;
        }

        context.Status.Report(new Notification(fonts.HasRefusals
            ? context.Texts.Format("status.saved.fontsRestricted", fileName, string.Join(", ", fonts.Restricted))
            : fidelity.IsPerfect
                ? context.Texts.Format("status.saved", fileName)
                : context.Texts.Format("status.saved.losses", fileName, fidelity.Losses.Count,
                    string.Join("; ", fidelity.Losses.Select(context.DiagnosticTexts.Describe).Select(text => text.TrimEnd('.', ' ')).Distinct(StringComparer.Ordinal)) + "."),
            fonts.HasRefusals || !fidelity.IsPerfect ? NotificationSeverity.Warning : NotificationSeverity.Info) { Succeeded = true });
        return true;
    }

    private async Task<bool> GuardedAsync(string path, Func<Task<bool>> save)
    {
        try
        {
            return await save().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Status.Report(context.FileErrors.Describe(ex, path, FileOperation.Save), NotificationSeverity.Error);
            return false;
        }
    }

    private void ReportOpened(string name, IReadOnlyList<Diagnostic> warnings)
    {
        if (warnings.Count == 0)
        {
            context.Status.Report(context.Texts.Format("status.opened", name), NotificationSeverity.Info);
            return;
        }

        foreach (var warning in warnings) context.Log.LogWarning("Opened {Document} with a warning: {Warning}", name, warning.ToString());

        context.Status.Report(warnings.Count == 1
            ? context.Texts.Format("status.opened.warning", name)
            : context.Texts.Format("status.opened.warnings", name, warnings.Count), NotificationSeverity.Warning);
        foreach (var warning in warnings.Take(MaxListedWarnings))
            context.Status.Report(context.DiagnosticTexts.Describe(warning), NotificationSeverity.Warning);
    }

    private const int MaxListedWarnings = 10;

    private void FailOpen(string name, IReadOnlyList<Diagnostic> diagnostics)
    {
        context.Log.LogWarning("Could not open {Document}: {Reasons}",
            name, diagnostics.Count == 0 ? "no diagnostic" : string.Join("; ", diagnostics.Select(diagnostic => diagnostic.ToString())));
        Fail("status.open.failed", diagnostics);
    }

    private void Fail(string key, IReadOnlyList<Diagnostic> diagnostics) =>
        context.Status.Report(context.Texts.Format(key,
            diagnostics.FirstOrDefault() is { } diagnostic ? context.DiagnosticTexts.Describe(diagnostic) : string.Empty), NotificationSeverity.Error);
}

public sealed class ModuleDocumentSaver(IDocumentFileServices services) : IDocumentSaver
{
    public bool CanSave(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return services.For(document) is not null;
    }

    public async Task<bool> SaveAsync(OpenDocument document, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (services.For(document) is not { } service) return false;

        if (document.Path is { Length: > 0 }) await service.SaveAsync(document, ct).ConfigureAwait(true);
        else await service.SaveAsAsync(document, ct).ConfigureAwait(true);

        return !document.IsModified;
    }
}
