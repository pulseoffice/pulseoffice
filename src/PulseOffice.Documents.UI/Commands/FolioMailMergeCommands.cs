using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioMailMergeCommands(
    IActiveFolioContext context,
    IMergeRecords records,
    IMailMergeEngine engine,
    IMergeDataReader reader,
    IFolioMergeOutput output,
    IFolioFieldRefresh refresh,
    PulseOffice.Data.UI.IDataImportFlow sources,
    PulseOffice.Document.Data.IDataTableLoader loader,
    IFileDialogService files,
    IFolioDocumentFactory documents,
    IDocumentWorkspace workspace,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.Platform.IAtomicFileWriter atomic,
    PulseOffice.Data.IExternalQueryGate documentQueries,
    FolioMailMergeFlow flow,
    IDocumentPrintFlow printing,
    IMergeFileReader mergeFiles,
    PulseOffice.Shell.IFileErrorTexts fileErrors,
    IFolioMergeNaming naming) : FolioCommandSet(context)
{

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Viewing("folio.view.dataSources") with { ReachesOutsideDocument = true, Surface = CommandSurface.Advanced, Execute = (_, ct) => sources.ManageConnectionsAsync(ct) },
        Editing("folio.mailMerge.source") with { ReachesOutsideDocument = true, MenuPath = "tools/mailMerge", Surface = CommandSurface.Advanced, Execute = (_, ct) => ChooseSourceAsync(ct) },
        Editing("folio.mailMerge.insertField") with { MenuPath = "tools/mailMerge", Surface = CommandSurface.Advanced, RunsDocumentQueries = true, Execute = (_, ct) => InsertFieldAsync(ct) },
        Merging("folio.mailMerge.preview") with
        {
            CheckedWhen = _ => Editor is { } editor && records.Previewing(editor.Document),
            Execute = (_, _) => Run(editor => Preview(editor, !records.Previewing(editor.Document))),
        },
        Merging("folio.mailMerge.first") with { Execute = (_, _) => Run(editor => Move(editor, 0)) },
        Merging("folio.mailMerge.previous") with { Execute = (_, _) => Run(editor => Move(editor, records.Current(editor.Document) - 1)) },
        Merging("folio.mailMerge.next") with { Execute = (_, _) => Run(editor => Move(editor, records.Current(editor.Document) + 1)) },
        Merging("folio.mailMerge.last") with { Execute = (_, _) => Run(editor => Move(editor, int.MaxValue)) },
        Prototype("folio.mailMerge.run") with
        {
            ReachesOutsideDocument = true,
            MenuPath = "tools/mailMerge",
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && engine.Fields(editor.Document).Count > 0,
            RunsDocumentQueries = true,
            Execute = (_, ct) => MergeAsync(ct),
        },
    ];

    private CommandDefinition Merging(string id) =>
        Viewing(id) with
        {
            MenuPath = "tools/mailMerge",
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && records.Data(editor.Document) is { Rows.Count: > 0 },
        };

    private Task Run(Action<FolioEditor> action)
    {
        if (Editor is { } editor) action(editor);
        return Task.CompletedTask;
    }

    private async Task ChooseSourceAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        await GuideAsync(editor, FolioMailMergeFlow.SourceStep, ct).ConfigureAwait(true);
    }

    private async Task GuideAsync(FolioEditor editor, int start, CancellationToken ct)
    {
        var data = records.Data(editor.Document);
        var guided = await flow.RunAsync(new FolioMailMergeFlowRequest(editor.Document, data, records.Current(editor.Document), start)
        {
            Load = (choice, token) => choice is null ? DataAsync(editor, token) : UseSourceAsync(editor, choice, token),
            Insert = column => InsertColumn(editor, column),
            LoadFile = token => UseFileAsync(editor, token),
        }, ct).ConfigureAwait(true);
        if (guided is not { } outcome) return;
        await ProduceAsync(editor, outcome.Data, outcome.Plan, ct).ConfigureAwait(true);
    }

    private async Task<MergeData?> UseSourceAsync(FolioEditor editor, PulseOffice.Data.UI.DataImportChoice choice, CancellationToken ct)
    {
        var loaded = await loader.LoadAsync(choice.Query with { MaxRows = 100_000 }, ct).ConfigureAwait(true);
        if (!loaded.Succeeded || loaded.Value is null)
        {
            status.Report(texts["folio.mailMerge.loadFailed"], NotificationSeverity.Error);
            return null;
        }
        var data = reader.From(loaded.Value, editor.Services.Cultures.For(editor.Document.Language));
        documentQueries.Grant(editor.Document, new PulseOffice.Data.ExternalQueryRequest(choice.Query.ConnectionId, choice.Query.Sql));
        editor.Change(() => editor.Document.MergeSource = new MailMergeSource(choice.DisplayName, choice.Query.Sql, MergeCommandType.Command) { ConnectionId = choice.Query.ConnectionId });
        records.Load(editor.Document, data);
        status.Report(texts.Format("folio.mailMerge.loaded", data.Rows.Count, data.Columns.Count), NotificationSeverity.Success);
        return data;
    }

    private async Task<MergeData?> UseFileAsync(FolioEditor editor, CancellationToken ct)
    {
        await using var chosen = await files.OpenFileAsync(texts["folio.mailMerge.fromFile"], mergeFiles.Filters, ct).ConfigureAwait(true);
        if (chosen is null) return null;
        await using var stream = await chosen.OpenRead(ct).ConfigureAwait(true);
        if (Loaded(editor, mergeFiles.Read(chosen.Path, stream)) is not { } data) return null;
        editor.Change(() => editor.Document.MergeSource = new MailMergeSource(chosen.Path, string.Empty, MergeCommandType.Table));
        return data;
    }

    private MergeData? Loaded(FolioEditor editor, PulseOffice.Foundation.Diagnostics.OperationResult<MergeData> read)
    {
        if (!read.Succeeded || read.Value is not { Columns.Count: > 0 } data)
        {
            status.Report(texts["folio.mailMerge.loadFailed"], NotificationSeverity.Error);
            return null;
        }
        records.Load(editor.Document, data);
        status.Report(texts.Format("folio.mailMerge.loaded", data.Rows.Count, data.Columns.Count), NotificationSeverity.Success);
        return data;
    }

    private async Task<MergeData?> DataAsync(FolioEditor editor, CancellationToken ct)
    {
        if (records.Data(editor.Document) is { } data) return data;
        if (editor.Document.MergeSource is { ConnectionId: null, Database: { Length: > 0 } path } && mergeFiles.Reads(path) && File.Exists(path))
        {
            await using var stream = File.OpenRead(path);
            return Loaded(editor, mergeFiles.Read(path, stream));
        }
        if (editor.Document.MergeSource is not { ConnectionId: { Length: > 0 } connection } source) return null;
        if (!await documentQueries.AllowAsync(editor.Document, [new PulseOffice.Data.ExternalQueryRequest(connection, source.Command)], ct).ConfigureAwait(true))
        {
            status.Report(texts["status.query.declined"]);
            return null;
        }
        var loaded = await loader.LoadAsync(new PulseOffice.Document.Embedding.DataQuerySource { ConnectionId = connection, Sql = source.Command, MaxRows = 100_000 }, ct).ConfigureAwait(true);
        if (!loaded.Succeeded || loaded.Value is null) return null;
        data = reader.From(loaded.Value, editor.Services.Cultures.For(editor.Document.Language));
        records.Load(editor.Document, data);
        return data;
    }

    private async Task InsertFieldAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        await GuideAsync(editor, FolioMailMergeFlow.FieldsStep, ct).ConfigureAwait(true);
    }

    private void InsertColumn(FolioEditor editor, string column)
    {
        using (editor.History.BeginTransaction("insert-field"))
        {
            var at = editor.Caret;
            editor.Insert((model, position) =>
            {
                at = position;
                model.InsertField(editor.Document, editor.History, position, TextFieldKind.Database, "«" + column + "»", column);
            }, "insert-field");
            refresh.UpdateFields(editor, new HashSet<string>(StringComparer.Ordinal) { at.ParagraphId });
        }
        editor.Refresh();
    }

    private void Preview(FolioEditor editor, bool on)
    {
        records.Preview(editor.Document, on);
        Refresh(editor);
    }

    private void Move(FolioEditor editor, int row)
    {
        records.Move(editor.Document, row);
        if (!records.Previewing(editor.Document)) records.Preview(editor.Document, true);
        Refresh(editor);
        status.Report(texts.Format("folio.mailMerge.record", records.Current(editor.Document) + 1, records.Data(editor.Document)?.Rows.Count ?? 0));
    }

    private void Refresh(FolioEditor editor) => refresh.ShowMergeRecord(editor);

    private async Task MergeAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var loaded = await DataAsync(editor, ct).ConfigureAwait(true);
        await GuideAsync(editor, loaded is { Rows.Count: > 0 } ? FolioMailMergeFlow.PreviewStep : FolioMailMergeFlow.SourceStep, ct).ConfigureAwait(true);
    }

    private async Task ProduceAsync(FolioEditor editor, MergeData data, FolioMergePlan plan, CancellationToken ct)
    {
        if (!plan.Selection.Equals(editor.Document.MergeSelection)) editor.History.ApplyOutsideHistory(() => editor.Document.MergeSelection = plan.Selection);
        var target = plan.Target;
        var rows = plan.Rows.Where(row => row >= 0 && row < data.Rows.Count).ToList();
        if (rows.Count == 0)
        {
            status.Report(texts["folio.mailMerge.noRecipients"], NotificationSeverity.Warning);
            return;
        }
        var nameColumn = plan.NameColumn;
        var template = editor.Document;
        var stem = naming.Stem(template);

        if (target is MergeTarget.SingleDocument or MergeTarget.Print)
        {
            var single = output.Single(template, data, rows);
            var merged = documents.CreateFrom(single.Document, texts.FormatPlain("folio.mailMerge.mergedTitle", stem));
            merged.MarkModified();
            workspace.Open(merged);
            if (target == MergeTarget.Print)
            {
                await printing.PrintAsync(merged, ct).ConfigureAwait(true);
                return;
            }
            status.Report(texts.Format("folio.mailMerge.done", single.Letters, rows.Count), NotificationSeverity.Success);
            return;
        }

        if (target == MergeTarget.SinglePdf)
        {
            var file = await files.SaveFileAsync(texts["command.folio.mailMerge.run.title"], stem + ".pdf", [new FileFilter("PDF", ["pdf"])], ct).ConfigureAwait(true);
            if (file is null) return;
            try
            {
                Report(await atomic.WriteAsync(file, stream => output.Pdf(template, data, rows, stream, stem), written => written.Succeeded, ct).ConfigureAwait(true), rows.Count);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Report(fileErrors.Describe(ex, file.Path, PulseOffice.Shell.FileOperation.Export), NotificationSeverity.Error);
            }
            return;
        }

        var extension = target switch { MergeTarget.DocxFiles => "docx", MergeTarget.PdfFiles => "pdf", _ => "odt" };
        var first = await files.SaveFileAsync(new SaveFileRequest(texts["folio.mailMerge.folder"], stem + "." + extension, [new FileFilter(extension.ToUpperInvariant(), [extension])]) { NameOnly = true }, ct).ConfigureAwait(true);
        if (first is null || Path.GetDirectoryName(first.Path) is not { Length: > 0 } folder) return;
        await first.DisposeAsync().ConfigureAwait(true);
        try
        {
            Report(output.Files(template, data, rows, target, folder, Path.GetFileNameWithoutExtension(first.Path), nameColumn), rows.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Report(fileErrors.Describe(ex, first.Path, PulseOffice.Shell.FileOperation.Export), NotificationSeverity.Error);
        }
    }

    private void Report(PulseOffice.Foundation.Diagnostics.OperationResult<int> result, int records) =>
        status.Report(result.Succeeded ? texts.Format("folio.mailMerge.done", result.Value, records) : texts["folio.mailMerge.failed"],
            result.Succeeded ? NotificationSeverity.Success : NotificationSeverity.Error);
}
