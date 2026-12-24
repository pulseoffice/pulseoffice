using PulseOffice.UI.Controls.Notifications;
using System.Globalization;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Security;
using PulseOffice.Sheets.UI;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellSignatureCommands(
    IDocumentWorkspace workspace,
    IDocumentOperationsCatalog operations,
    IMacroSigner macroSigner,
    IDocumentSignatureService signatures,
    ICertificateChoices certificates,
    IPdfSigner pdf,
    IFileDialogService files,
    ISignedDocumentTracker tracker,
    IFileStamps stamps,
    IDocumentLocks locks,
    ILockHolderTexts holders,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Opening.IReportedOpening opener)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("shell.file.signatures"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            Execute = (_, ct) => SignaturesAsync(ct),
        },

        new CommandDefinition
        {
            Id = new CommandId("shell.tools.macroSignature"),
            IconKey = "shell.tools.macroSignature",
            MenuPath = "tools/macros",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Holder() is { SignableMacros.Count: > 0 } || Holder()?.MacroSignature is not null,
            UnavailableReasonKeyWhen = _ => Holder() is { SignableMacros.Count: 0, MacroSignature: null } ? "signature.macro.nothingToSign" : null,
            Execute = (_, ct) => MacroSignatureAsync(ct),
        },

        new CommandDefinition
        {
            Id = new CommandId("shell.file.signPdf"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => SignPdfAsync(ct),
        },
    ];

    private async Task SignaturesAsync(CancellationToken ct)
    {
        if (workspace.Active is not { Path: { Length: > 0 } path, IsModified: false } document || !signatures.CanSign(path))
        {
            status.Report(texts["signature.saveFirst"], NotificationSeverity.Warning, NotificationRemedies.Save);
            return;
        }

        var existing = signatures.Read(path);

        var request = await dialogs.ShowAsync<SignatureRequest>(
            new SignaturesView(
                [.. existing.Select(signature => new SignatureRow(
                    signature.Signer.Name, signature.Signer.Issuer, signature.SignedOn, signature.Signer.NotAfter,
                    Health(signature.Status), texts["signature.status." + Lower(signature.Status.ToString())], signature.Signer.Thumbprint))],
                certificates,
                texts),
            new DialogOptions { TitleKey = "command.shell.file.signatures.title", PreferredWidth = 600 },
            ct).ConfigureAwait(true);

        if (request is null) return;

        if (locks.Obstacle(document, path) is { } holder)
        {
            status.Report(texts.Format("share.heldByOther", holders.Name(holder)), NotificationSeverity.Error);
            return;
        }

        var foreign = document.Stamp is { } known && await stamps.ChangedAsync(path, known, ct).ConfigureAwait(true);

        if (request.Kind == SignatureRequestKind.RemoveAll)
        {
            foreach (var signature in existing) signatures.Remove(path, signature.Signer.Thumbprint);

            await RestampAsync(document, path, foreign, ct).ConfigureAwait(true);
            Refresh(path);
            status.Report(texts["signature.removed"]);
            return;
        }

        if (request.Certificate is not { } chosen) return;

        try
        {
            signatures.Sign(path, chosen);
            await RestampAsync(document, path, foreign, ct).ConfigureAwait(true);
            Refresh(path);
            status.Report(texts["signature.added"], NotificationSeverity.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
        {
            status.Report(texts["signature.failed"], NotificationSeverity.Error);
        }
    }

    private async Task RestampAsync(OpenDocument document, string path, bool changedByOthers, CancellationToken ct)
    {
        if (!changedByOthers) document.Stamp = await stamps.CurrentAsync(path, ct).ConfigureAwait(true);
    }

    private void Refresh(string path)
    {
        if (string.Equals(tracker.Path, path, StringComparison.Ordinal)) tracker.Refresh();
    }

    private SignatureHealth Health(SignatureStatus status) => status switch
    {
        SignatureStatus.Valid => SignatureHealth.Valid,
        SignatureStatus.Broken => SignatureHealth.Broken,
        _ => SignatureHealth.Warning,
    };

    private async Task SignPdfAsync(CancellationToken ct)
    {
        var chosen = await files.OpenFileAsync(
            texts["signPdf.choose"], [new FileFilter("PDF", ["*.pdf"])], ct).ConfigureAwait(true);

        if (chosen is null) return;

        if (!pdf.IsPdf(chosen.Path))
        {
            status.Report(texts["signPdf.notPdf"], NotificationSeverity.Error);
            return;
        }

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(
                Describe(pdf.Read(chosen.Path)),
                [
                    new CertificateField("certificate", texts["signature.certificate"], certificates),
                    new TextField("reason", texts["signPdf.reason"], string.Empty),
                    new TextField("place", texts["signPdf.place"], string.Empty),
                    new CheckField("visible", texts["signPdf.visible"], false),
                ],
                texts),
            new DialogOptions { TitleKey = "command.shell.file.signPdf.title", PreferredWidth = 520 },
            ct).ConfigureAwait(true);

        if (values is null) return;

        if (values["certificate"] is not CertificateAnswer { Certificate: { } certificate }) return;

        try
        {
            var appearance = values.TryGetValue("visible", out var visible) && visible is true
                ? new PdfSignatureAppearance(texts["signPdf.signedBy"], texts["signPdf.date"], texts["signPdf.reason"], texts["signPdf.place"])
                : null;
            pdf.Sign(chosen.Path, certificate, values["reason"] as string, values["place"] as string, appearance);
            var signedPath = chosen.Path;
            status.Report(texts.Format("signPdf.done", chosen.Name), NotificationSeverity.Success,
                new CallbackNotificationAction("notification.action.open", () => opener.OpenFile(signedPath)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.Cryptography.CryptographicException)
        {
            status.Report(texts["signature.failed"], NotificationSeverity.Error);
        }
    }

    private IMacroSignatureHolder? Holder() =>
        workspace.Active is { } document ? operations.For(document)?.MacroSigning(document) : null;

    private async Task MacroSignatureAsync(CancellationToken ct)
    {
        if (workspace.Active is not { } document || Holder() is not { } holder) return;

        var macros = holder.SignableMacros;
        var current = holder.MacroSignature;

        var actions = new List<string> { texts["signature.keep"] };
        if (macros.Count > 0) actions.Add(texts["signature.macro.sign"]);
        if (current is not null) actions.Add(texts["signature.macro.remove"]);

        List<FormField> fields = [new ChoiceField("action", texts["signature.action"], actions, Math.Min(1, actions.Count - 1))];
        if (macros.Count > 0)
            fields.Add(new CertificateField("certificate", texts["signature.certificate"], certificates)
            {
                ShownWhen = answers => answers["action"] is int index && actions[index] == texts["signature.macro.sign"],
            });

        var explanation = texts.Format("signature.macroExplanation", macros.Count) + "\n\n" + DescribeMacros(macros, current);

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(explanation, fields, texts),
            new DialogOptions { TitleKey = "command.shell.tools.macroSignature.title", PreferredWidth = 520 },
            ct).ConfigureAwait(true);
        if (values is null) return;

        var chosen = actions[values["action"] is int a ? a : 0];
        MacroSignature? next;
        if (chosen == texts["signature.macro.sign"])
        {
            if (values["certificate"] is not CertificateAnswer { Certificate: { } certificate }) return;
            try
            {
                next = macroSigner.Sign(macros, certificate);
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Security.Cryptography.CryptographicException)
            {
                status.Report(texts["signature.failed"], NotificationSeverity.Error);
                return;
            }
        }
        else if (chosen == texts["signature.macro.remove"]) next = null;
        else return;

        holder.MacroSignature = next;
        document.History.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts["command.shell.tools.macroSignature.title"],
            () => holder.MacroSignature = next,
            () => holder.MacroSignature = current));

        status.Report(next is null ? texts["signature.macro.removed"] : texts.Format("signature.macroSigned", next.Signer.Name),
            next is null ? NotificationSeverity.Info : NotificationSeverity.Success);
    }

    private string DescribeMacros(IReadOnlyList<(string Name, string Language, string Source)> macros, MacroSignature? signature) =>
        signature is null
            ? texts["signature.macro.none"]
            : texts.Format("signature.macro.signedBy",
                signature.Signer.Name, signature.SignedOn.ToString("g", CultureInfo.CurrentCulture),
                texts["signature.status." + Lower(macroSigner.Verify(macros, signature).ToString())]);

    private string Describe(IReadOnlyList<DocumentSignature> existing) =>
        existing.Count == 0
            ? texts["signature.none"]
            : string.Join('\n', existing.Select(signature => string.Format(
                CultureInfo.CurrentCulture,
                "{0} — {1:g} — {2}",
                signature.Signer.Name,
                signature.SignedOn,
                texts["signature.status." + Lower(signature.Status.ToString())])));

    private static string Lower(string value) =>
        value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value[1..];
}
