using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellPasswordCommands(
    IDocumentWorkspace workspace,
    IEnumerable<IDocumentSaver> savers,
    IDocumentFileServices services,
    IUnencryptedSaveGuard unencrypted,
    IDocumentPasswordGate gate,
    IDocumentFormatFamily families,
    IStatusBarService status,
    ITextCatalog texts)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("shell.file.password"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => workspace.Active is { } document && savers.Any(saver => saver.CanSave(document)),
            Execute = (_, ct) => ProtectAsync(ct),
        },
    ];

    private async Task ProtectAsync(CancellationToken ct)
    {
        if (workspace.Active is not { } document) return;
        if (savers.FirstOrDefault(saver => saver.CanSave(document)) is not { } saver) return;

        var previous = document.Protection;
        var encryptable = previous is not null || document.Path is not { Length: > 0 } current || !File.Exists(current) || gate.CanProtectFile(current);
        if (!encryptable && !await unencrypted.AskOpenDocumentAsync(document.Title, ct).ConfigureAwait(true)) return;
        if (await gate.ChooseProtectionAsync(document.Title, previous is not null, !encryptable || families.IsOpenDocument(TargetOf(document)), ct).ConfigureAwait(true) is not { } choice) return;
        if (previous is null && choice.Protection is null)
        {
            status.Report(texts.Format("status.password.none", document.Title));
            return;
        }

        document.Protection = choice.Protection;
        if (!await SaveAsync(document, saver, encryptable, ct).ConfigureAwait(true)
            || document.Path is not { Length: > 0 } path
            || gate.IsProtected(path) != choice.Protection is not null)
        {
            document.Protection = previous;
            return;
        }

        status.Report(texts.Format(choice.Protection switch
        {
            null => "status.password.removed",
            PulseOffice.Formats.Packaging.Encryption.OpenPgpProtection => "status.password.recipients",
            _ => "status.password.set",
        }, document.Title), NotificationSeverity.Success);
    }

    private static string? TargetOf(OpenDocument document) =>
        document.Path is { Length: > 0 } path ? path
        : document.SuggestedExtension is { Length: > 0 } suggested ? "document" + suggested
        : null;

    private async Task<bool> SaveAsync(OpenDocument document, IDocumentSaver saver, bool encryptable, CancellationToken ct) =>
        encryptable
            ? await saver.SaveAsync(document, ct).ConfigureAwait(true)
            : services.For(document) is { } service && await service.SaveAsNativeAsync(document, ct).ConfigureAwait(true);
}
