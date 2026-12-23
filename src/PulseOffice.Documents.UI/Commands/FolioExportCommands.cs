using Microsoft.Extensions.Logging;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioExportCommands(
    IActiveFolioContext context,
    ITextDocumentFormatRegistry formats,
    IFileDialogService files,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    IAtomicFileWriter atomic,
    IFileErrorTexts fileErrors,
    IFolioExportPictures pictures,
    IDiagnosticTexts diagnostics,
    IDocumentWorkspace workspace,
    ILogger<FolioExportCommands> logger) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Exporting("folio.file.exportEpub", "epub", "dialog.exportEpub.title", ask: true),
        Exporting("folio.file.exportEpubDirect", "epub", "dialog.exportEpub.title", ask: false),
        Exporting("folio.file.exportXhtml", "xhtml", "dialog.exportXhtml.title", ask: false),
    ];

    private CommandDefinition Exporting(string id, string extension, string chooserTitleKey, bool ask) =>
        Viewing(id) with
        {
            MenuPath = "file/export",
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => ExportAsync(extension, chooserTitleKey, ask, ct),
        };

    private async Task ExportAsync(string extension, string chooserTitleKey, bool ask, CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var document = editor.Document;
        var properties = document.Properties;
        var stem = SuggestedStem(editor, properties);
        if (ask)
        {
            var values = await dialogs.ShowAsync<Dictionary<string, object>>(new FormPromptView(texts["folio.export.epub.explanation"],
            [
                new TextField("title", texts["pdf.export.title"], properties.Title is { Length: > 0 } title ? title : stem),
                new TextField("author", texts["pdf.export.author"], properties.Author ?? string.Empty),
                new TextField("language", texts["folio.export.epub.language"], document.Language ?? string.Empty, texts["folio.export.epub.languageHint"]),
                new TextField("description", texts["folio.export.epub.description"], properties.Description ?? string.Empty),
            ], texts), new DialogOptions { TitleKey = "command.folio.file.exportEpub.title", PreferredWidth = 460 }, ct).ConfigureAwait(true);
            if (values is null) return;
            document = document.Clone();
            document.Properties.Title = (string)values["title"];
            document.Properties.Author = (string)values["author"];
            document.Properties.Description = (string)values["description"];
            document.Language = ((string)values["language"]).Trim() is { Length: > 0 } language ? language : document.Language;
        }

        if (formats.WriterFor("export." + extension) is not { } writer) return;
        var name = stem + "." + extension;
        var chosen = await files.SaveFileAsync(texts[chooserTitleKey], name, [new FileFilter(writer.Format.DisplayName, [.. writer.Format.Extensions.Select(item => item.TrimStart('.'))])], ct).ConfigureAwait(true);
        if (chosen is null) return;
        document = pictures.AsPictures(document);

        try
        {
            var written = await atomic.WriteAsync(chosen, stream => writer.Write(document, stream), result => result.Succeeded, ct).ConfigureAwait(true);
            if (!written.Succeeded)
            {
                status.Report(texts["status.export.failed"], NotificationSeverity.Error);
                return;
            }
            var fidelity = writer.CheckFidelity(document);
            status.Report(fidelity.IsPerfect
                ? texts.Format("folio.export.done", chosen.Name)
                : texts.Format("folio.export.losses", chosen.Name, fidelity.Losses.Count,
                    string.Join("; ", fidelity.Losses.Select(diagnostics.Describe).Select(text => text.TrimEnd('.', ' ')).Distinct(StringComparer.Ordinal)) + "."),
                fidelity.IsPerfect ? NotificationSeverity.Success : NotificationSeverity.Warning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Could not write the export {Name}: {Reason}", chosen.Name, ex.Message);
            status.Report(fileErrors.Describe(ex, chosen.Path, FileOperation.Export), NotificationSeverity.Error);
        }
    }

    private string SuggestedStem(FolioEditor editor, PulseOffice.Document.Metadata.DocumentProperties properties) =>
        Path.GetFileNameWithoutExtension(editor.Document.FileName) is { Length: > 0 } stem ? stem
        : workspace.Active is { } open && ReferenceEquals(open.Model, editor.Document) && Path.GetFileNameWithoutExtension(open.Title) is { Length: > 0 } shown ? shown
        : properties.Title is { Length: > 0 } title ? title
        : texts["document.defaultName"];
}
