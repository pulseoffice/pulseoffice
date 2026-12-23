using PulseOffice.Desktop.Composition;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round353PasswordTargetTests
{
    public class RecordingGate : System.Reflection.DispatchProxy
    {
        public static readonly List<bool> Offered = [];

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == nameof(IDocumentPasswordGate.ChooseProtectionAsync))
            {
                lock (Offered) Offered.Add((bool)args![2]!);
                return Task.FromResult<ProtectionChoice?>(null);
            }
            return targetMethod?.ReturnType is { IsValueType: true } type && type != typeof(void) ? Activator.CreateInstance(type) : null;
        }
    }

    private sealed class AnySaver : IDocumentSaver
    {
        public bool CanSave(OpenDocument document) => true;

        public Task<bool> SaveAsync(OpenDocument document, CancellationToken ct = default) => Task.FromResult(false);
    }

    private sealed class Proceed : IUnencryptedSaveGuard
    {
        public Task<UnencryptedSaveAnswer> AskSaveAsync(OpenDocument document, string path, CancellationToken ct = default) => Task.FromResult(UnencryptedSaveAnswer.Proceed);

        public Task<bool> AskOpenDocumentAsync(string documentName, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static async Task<bool> OfferedFor(string? path, string? suggested, bool prefersOfficeOpenXml)
    {
        var workspace = new DocumentWorkspace();
        var document = new OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "lettera", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack())
        {
            SuggestedExtension = suggested,
        };
        if (path is not null) document.RestoreLocation(Path.Combine(PulseOffice.Testing.TestTemp.Root, "round353-absent", path));
        workspace.Open(document);
        var history = new NotificationHistory(TimeProvider.System);
        var status = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), history);
        var gate = System.Reflection.DispatchProxy.Create<IDocumentPasswordGate, RecordingGate>();
        var commands = new ShellPasswordCommands(workspace, [new AnySaver()], new DocumentFileServices([]), new Proceed(), gate,
            new DocumentFormatFamily(new FixedDefaultSaveFormat(prefersOfficeOpenXml)), status, new TextCatalog(UiLanguage.Italian));
        lock (RecordingGate.Offered) RecordingGate.Offered.Clear();

        await commands.GetCommands().Single().Execute(CommandContext.Empty, TestContext.Current.CancellationToken);

        lock (RecordingGate.Offered) return Assert.Single(RecordingGate.Offered);
    }

    [Fact]
    public async Task OpenPgp_recipients_follow_the_format_the_document_is_saved_in()
    {
        Assert.False(await OfferedFor("lettera.docx", null, false));
        Assert.True(await OfferedFor("lettera.odt", null, true));
        Assert.False(await OfferedFor(null, null, true));
        Assert.True(await OfferedFor(null, null, false));
        Assert.False(await OfferedFor(null, ".docx", false));
    }
}
