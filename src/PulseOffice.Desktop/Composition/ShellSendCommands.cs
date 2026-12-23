using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Formats.Pdf;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellSendCommands(
    IDocumentWorkspace workspace,
    IDocumentOperationsCatalog operations,
    IPdfExporter exporter,
    IMailComposerProvider composers,
    IFileSharingProvider sharing,
    IShellOpener opener,
    IStatusBarService status,
    ITextCatalog texts,
    IDiagnosticTexts diagnostics,
    PulseOffice.Platform.ITemporaryFiles temporary,
    IDocumentCopyWriter copies,
    IFileErrorTexts fileErrors,
    ILogger<ShellSendCommands> logger)
{
    private enum Attachment { AsSaved, OpenDocument, Office, Pdf }

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Send("shell.file.sendMail", ct => MailAsync(Attachment.AsSaved, ct)) with { Irreversible = true },
        Send("shell.file.sendMailAsOdf", ct => MailAsync(Attachment.OpenDocument, ct)) with { Irreversible = true },
        Send("shell.file.sendMailAsOffice", ct => MailAsync(Attachment.Office, ct)) with { Irreversible = true },
        Send("shell.file.sendMailAsPdf", ct => MailAsync(Attachment.Pdf, ct)) with { Irreversible = true },
        Send("shell.file.sendBluetooth", BluetoothAsync) with { Irreversible = true },
        Send("shell.file.webPreview", PreviewAsync),
    ];

    private CommandDefinition Send(string id, Func<CancellationToken, Task> run) => new()
    {
        Id = new CommandId(id),
        MenuPath = "file/send",
        Surface = CommandSurface.Advanced,
        RequiredState = DocumentState.DocumentOpen,
        EnabledWhen = _ => operations.For(workspace.Active) is not null,
        Execute = (_, ct) => run(ct),
    };

    private (IDocumentOperations Operations, OpenDocument Document)? Active() =>
        workspace.Active is { } document && operations.For(document) is { } found ? (found, Committed(document)) : null;

    private static OpenDocument Committed(OpenDocument document)
    {
        document.CommitPendingEdits();
        return document;
    }

    private async Task MailAsync(Attachment kind, CancellationToken ct)
    {
        if (Active() is not { } active) return;

        var composer = composers.Current;

        if (!composer.IsAvailable)
        {
            status.Report(texts["mail.unavailable"], NotificationSeverity.Warning);
            return;
        }

        if (!composer.SupportsAttachments)
        {
            status.Report(texts["mail.noAttachments"], NotificationSeverity.Warning);
            return;
        }

        if (Export(active.Operations, active.Document, kind) is not { } file)
        {
            status.Report(texts["mail.exportFailed"], NotificationSeverity.Error);
            return;
        }

        var result = await composer.ComposeAsync(new MailDraft
        {
            Subject = active.Operations.SuggestedName(active.Document),
            Attachments = [file],
        }, ct).ConfigureAwait(true);

        if (!result.Succeeded) Log("mail", result.Diagnostics[0]);
        status.Report(result.Succeeded
            ? texts.Format("mail.composed", composer.DisplayName)
            : MailFailure(result.Diagnostics[0]),
            result.Succeeded ? NotificationSeverity.Info : NotificationSeverity.Error);
    }

    private void Log(string action, Diagnostic failure) =>
        logger.LogWarning("Could not hand the document over by {Action}: {Code} {Reason}", action, failure.Code, failure.Message);

    private string MailFailure(Diagnostic failure) =>
        failure.Code == "MAIL003" ? diagnostics.Describe(failure) : texts.Format("mail.failed", diagnostics.Describe(failure));

    private async Task BluetoothAsync(CancellationToken ct)
    {
        if (Active() is not { } active) return;

        var transfer = sharing.Current;

        if (!transfer.IsAvailable)
        {
            status.Report(texts["bluetooth.unavailable"], NotificationSeverity.Warning);
            return;
        }

        if (Export(active.Operations, active.Document, Attachment.AsSaved) is not { } file)
        {
            status.Report(texts["mail.exportFailed"], NotificationSeverity.Error);
            return;
        }

        var result = await transfer.SendAsync([file], ct).ConfigureAwait(true);

        if (!result.Succeeded) Log("Bluetooth", result.Diagnostics[0]);
        status.Report(result.Succeeded
            ? texts.Format("bluetooth.sent", transfer.DisplayName)
            : texts.Format("bluetooth.failed", diagnostics.Describe(result.Diagnostics[0])),
            result.Succeeded ? NotificationSeverity.Info : NotificationSeverity.Error);
    }

    private string? Export(IDocumentOperations module, OpenDocument document, Attachment kind)
    {
        var extension = kind switch
        {
            Attachment.OpenDocument => module.NativeExtension,
            Attachment.Office => module.OfficeExtension,
            Attachment.Pdf => "pdf",
            _ => SavedExtension(document) ?? module.NativeExtension,
        };

        var folder = temporary.NewFolder("send-");
        var file = Path.Combine(folder, $"{module.SuggestedName(document)}.{extension}");

        if (extension == "pdf")
        {
            if (module.BuildPrintable(document) is not { } printable) return null;

            using var pdf = File.Create(file);
            var properties = module.Properties(document);
            var written = exporter.Write(printable, pdf, new PdfExportOptions(
                properties?.Title is { } title && !string.IsNullOrWhiteSpace(title) ? title : module.SuggestedName(document),
                properties?.Author ?? string.Empty, properties?.Subject ?? string.Empty)
            {
                Keywords = string.Join(", ", properties?.Keywords ?? []),
                Language = properties?.Language,
            });
            if (!written.Succeeded) return null;
            WarnIfUnprotected(document, file, DocumentCopyOutcome.WrittenWithoutPassword);
            return file;
        }

        var outcome = copies.Write(document, file);
        if (outcome == DocumentCopyOutcome.Failed) return null;
        WarnIfUnprotected(document, file, outcome);
        return file;
    }

    private void WarnIfUnprotected(OpenDocument document, string file, DocumentCopyOutcome outcome)
    {
        if (document.Protection is null || outcome != DocumentCopyOutcome.WrittenWithoutPassword) return;
        status.Report(texts.Format("status.save.passwordOdfOnly", Path.GetFileName(file)), NotificationSeverity.Warning);
    }

    private static string? SavedExtension(OpenDocument document) =>
        document.Path is { Length: > 0 } path && Path.GetExtension(path) is { Length: > 1 } extension
            ? extension[1..].ToLowerInvariant()
            : null;

    private static string PreviewTitle(IDocumentOperations module, OpenDocument document) =>
        module.Properties(document)?.Title is { Length: > 0 } title && !string.IsNullOrWhiteSpace(title)
            ? title
            : module.SuggestedName(document);

    private static string Titled(string html, string title)
    {
        var start = html.IndexOf("<title>", StringComparison.OrdinalIgnoreCase);
        var end = start < 0 ? -1 : html.IndexOf("</title>", start, StringComparison.OrdinalIgnoreCase);
        if (end < 0) return html;
        var content = start + "<title>".Length;
        return string.Concat(html.AsSpan(0, content), System.Net.WebUtility.HtmlEncode(title), html.AsSpan(end));
    }

    private async Task PreviewAsync(CancellationToken ct)
    {
        if (Active() is not { } active) return;

        if (active.Operations.RenderHtml(active.Document) is not { } html)
        {
            status.Report(texts["status.print.empty"], NotificationSeverity.Warning);
            return;
        }

        var file = Path.Combine(temporary.NewFolder("preview-"), "preview.html");

        try
        {
            File.WriteAllText(file, Titled(html, PreviewTitle(active.Operations, active.Document)));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            status.Report(fileErrors.Describe(failure, file, FileOperation.Export), NotificationSeverity.Error);
            return;
        }

        var opened = await opener.OpenFileAsync(file, ct).ConfigureAwait(true);
        if (!opened.Succeeded) Log("web preview", opened.Diagnostics[0]);

        status.Report(opened.Succeeded
            ? texts["web.previewOpened"]
            : diagnostics.Describe(opened.Diagnostics[0]),
            opened.Succeeded ? NotificationSeverity.Info : NotificationSeverity.Error);
    }
}
