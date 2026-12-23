using PulseOffice.Desktop.Composition;
using PulseOffice.Formats.Packaging.Encryption;
using PulseOffice.Formats.Packaging.Encryption.OpenPgp;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Prompts;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShellPasswordCommandsTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-password-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class AskForPassword : IDocumentPasswordPrompt
    {
        public Task<string?> AskAsync(string documentName, bool retry, CancellationToken ct) => Task.FromResult<string?>(null);

        public Task<SecretKeyAnswer?> AskSecretKeyAsync(string documentName, OpenPgpKeyProblem problem, CancellationToken ct) =>
            Task.FromResult<SecretKeyAnswer?>(null);

        public Task<ProtectionRequest?> AskProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, OpenPgpKeyProblem problem, CancellationToken ct) =>
            Task.FromResult<ProtectionRequest?>(new PasswordRequest(Password));

        public string? Password { get; init; } = "segreto";
    }

    private sealed class Unencrypted(bool openDocument) : IUnencryptedSaveGuard
    {
        public int Asked { get; private set; }

        public Task<UnencryptedSaveAnswer> AskSaveAsync(OpenDocument document, string path, CancellationToken ct = default) =>
            Task.FromResult(UnencryptedSaveAnswer.Proceed);

        public Task<bool> AskOpenDocumentAsync(string documentName, CancellationToken ct = default)
        {
            Asked++;
            return Task.FromResult(openDocument);
        }
    }

    private sealed class PlainSaver : IDocumentSaver
    {
        public bool CanSave(OpenDocument document) => true;

        public int Saves { get; private set; }

        public async Task<bool> SaveAsync(OpenDocument document, CancellationToken ct = default)
        {
            Saves++;
            await File.WriteAllBytesAsync(document.Path!, [0x50, 0x4B, 0x03, 0x04], ct);
            document.MarkSaved(document.Path!, Path.GetFileName(document.Path!));
            return true;
        }
    }

    private (OpenDocument Document, PlainSaver Saver, NotificationHistory History, CommandDefinition Command) Prepared(string name, string? password, Unencrypted unencrypted)
    {
        var path = Path.Combine(_folder, name);
        var workspace = new DocumentWorkspace();
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "lettera", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());
        document.RestoreLocation(path);
        workspace.Open(document);
        var history = new NotificationHistory(TimeProvider.System);
        var status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), history);
        var openPgp = new BouncyCastleOpenPgp();
        var gate = new DocumentPasswordGate(new OdfPackageEncryption(), new PulseOffice.Formats.Packaging.Encryption.Ooxml.OoxmlPackageEncryption(new PulseOffice.Formats.Packaging.Encryption.Ooxml.CompoundFile()), new AskForPassword { Password = password }, openPgp, new OpenPgpProtectionFactory(openPgp), Microsoft.Extensions.Logging.Abstractions.NullLogger<DocumentPasswordGate>.Instance);
        var saver = new PlainSaver();
        var commands = new ShellPasswordCommands(workspace, [saver], new DocumentFileServices([]), unencrypted, gate, new DocumentFormatFamily(new FixedDefaultSaveFormat(false)), status, new TextCatalog(UiLanguage.Italian));
        return (document, saver, history, commands.GetCommands().Single());
    }

    [Fact]
    public async Task A_saved_file_that_cannot_be_encrypted_is_announced_before_the_password()
    {
        var unencrypted = new Unencrypted(openDocument: false);
        var (document, saver, _, command) = Prepared("lettera.docx", "segreto", unencrypted);
        await File.WriteAllBytesAsync(document.Path!, [0x50, 0x4B, 0x03, 0x04], TestContext.Current.CancellationToken);

        await command.Execute(CommandContext.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(1, unencrypted.Asked);
        Assert.Equal(0, saver.Saves);
        Assert.Null(document.Protection);
    }

    [Fact]
    public async Task Removing_a_password_that_is_not_there_saves_nothing_and_says_so()
    {
        var (_, saver, history, command) = Prepared("lettera.odt", null, new Unencrypted(openDocument: false));

        await command.Execute(CommandContext.Empty, TestContext.Current.CancellationToken);

        Assert.Equal(0, saver.Saves);
        Assert.DoesNotContain(history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Success);
    }

    [Fact]
    public async Task La_password_su_un_formato_che_non_si_cifra_non_si_annuncia_e_non_resta_sul_documento()
    {
        var (document, _, history, command) = Prepared("lettera.docx", "segreto", new Unencrypted(openDocument: true));

        await command.Execute(CommandContext.Empty, TestContext.Current.CancellationToken);

        Assert.Null(document.Protection);
        Assert.DoesNotContain(history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Success);
    }
}
