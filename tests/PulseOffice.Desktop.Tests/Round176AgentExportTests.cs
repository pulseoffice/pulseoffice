using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.UI;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public class Round176AgentExportTests
{
    public class Inert : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.ReturnType is { IsValueType: true } type && type != typeof(void) ? Activator.CreateInstance(type) : null;
    }

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, Inert>();

    public class Spreadsheet : System.Reflection.DispatchProxy
    {
        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_WritableExtensions" => new[] { "ods", "xlsx", "csv" },
            "CheckFidelity" => new PulseOffice.Formats.FidelityReport([PulseOffice.Foundation.Diagnostics.Diagnostic.Warning("CSV001", "CSV holds a single sheet: only 'Second' is saved.")]),
            _ => targetMethod?.ReturnType is { IsValueType: true } type && type != typeof(void) ? Activator.CreateInstance(type) : null,
        };
    }

    private sealed class InlineUi : IAgentUiThread
    {
        public Task<T> InvokeAsync<T>(Func<Task<T>> work) => work();
    }

    private sealed class OneModule(IDocumentOperations module) : IDocumentOperationsCatalog
    {
        public IReadOnlyList<IDocumentOperations> All => [module];

        public IDocumentOperations? For(OpenDocument? document) => module;
    }

    private sealed class RecordingCopies : IDocumentCopyWriter
    {
        public List<string> Paths { get; } = [];

        public DocumentCopyOutcome Write(OpenDocument document, string path)
        {
            Paths.Add(path);
            return DocumentCopyOutcome.Written;
        }
    }

    [Fact]
    public async Task An_agent_export_goes_through_the_copy_writer_that_keeps_the_password()
    {
        var workspace = new DocumentWorkspace();
        var ids = new AgentDocumentIds();
        var copies = new RecordingCopies();
        var services = new ShellAgentServices(
            workspace, Fake<IDocumentOpenRouter>(), Fake<IDocumentFileServices>(), new OneModule(System.Reflection.DispatchProxy.Create<IDocumentOperations, Spreadsheet>()),
            Fake<PulseOffice.Formats.Pdf.IPdfExporter>(), Fake<PulseOffice.Platform.IAtomicFileWriter>(), copies,
            new PulseOffice.UI.Commands.CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>()), () => null!, ids, new InlineUi(),
            Fake<IAgentPageRenderer>(), Fake<PulseOffice.Localization.ITextCatalog>(), Fake<IUnattendedOpening>(),
            Fake<PulseOffice.UI.Commands.ICommandEffectChecks>(), new AgentOperationGate(workspace, Fake<PulseOffice.UI.Controls.Services.IDialogService>()));
        var document = new OpenDocument(ModuleKind.Sheets, "Secret", new Avalonia.Controls.Panel(), new UndoStack());
        workspace.Open(document);
        var path = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round176-secret.ods");

        var written = await new ShellAgentWorkspace(services).ExportAsync(ids.IdOf(document), path, TestContext.Current.CancellationToken);

        Assert.Equal(path, written.Path);
        Assert.Equal([path], copies.Paths);
    }

    [Fact]
    public async Task Round353_an_agent_export_reports_the_losses_and_refuses_formats_the_module_cannot_write()
    {
        var workspace = new DocumentWorkspace();
        var ids = new AgentDocumentIds();
        var copies = new RecordingCopies();
        var services = new ShellAgentServices(
            workspace, Fake<IDocumentOpenRouter>(), Fake<IDocumentFileServices>(), new OneModule(System.Reflection.DispatchProxy.Create<IDocumentOperations, Spreadsheet>()),
            Fake<PulseOffice.Formats.Pdf.IPdfExporter>(), Fake<PulseOffice.Platform.IAtomicFileWriter>(), copies,
            new PulseOffice.UI.Commands.CommandRegistry(Fake<PulseOffice.Localization.ITextCatalog>()), () => null!, ids, new InlineUi(),
            Fake<IAgentPageRenderer>(), Fake<PulseOffice.Localization.ITextCatalog>(), Fake<IUnattendedOpening>(),
            Fake<PulseOffice.UI.Commands.ICommandEffectChecks>(), new AgentOperationGate(workspace, Fake<PulseOffice.UI.Controls.Services.IDialogService>()));
        var document = new OpenDocument(ModuleKind.Sheets, "Book", new Avalonia.Controls.Panel(), new UndoStack());
        workspace.Open(document);
        var agent = new ShellAgentWorkspace(services);

        var written = await agent.ExportAsync(ids.IdOf(document), Path.Combine(PulseOffice.Testing.TestTemp.Root, "round353.csv"), TestContext.Current.CancellationToken);
        var refused = await Assert.ThrowsAsync<AgentHostException>(() => agent.ExportAsync(ids.IdOf(document), Path.Combine(PulseOffice.Testing.TestTemp.Root, "round353.tsv"), TestContext.Current.CancellationToken));

        Assert.Equal("CSV001", Assert.Single(written.Losses).Code);
        Assert.Contains(".csv", refused.Message, StringComparison.Ordinal);
        Assert.Equal(["pdf", "ods", "xlsx", "csv"], await agent.ExportFormatsAsync(ids.IdOf(document), TestContext.Current.CancellationToken));
    }
}
