using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Documents.UI;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class FolioGeneratedAndWindowStatusTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task Generated_documents_open_modified_and_an_unfocused_window_keeps_its_live_word_count() => _session.Dispatch(async () =>
    {
        var dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-generated-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, dataHome);
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var primary = provider.GetRequiredService<ShellWindow>();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var executor = provider.GetRequiredService<CommandExecutor>();
        async Task Run(string id)
        {
            await executor.ExecuteAsync(registry.Find(new CommandId(id))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
        }
        try
        {
            primary.Show();
            await Run("shell.file.new.documents");
            var source = workspace.Active!;
            var editor = Assert.IsType<FolioView>(source.View).Editor;
            editor.Type("Plan");
            await Run("folio.style.heading1");
            editor.SplitParagraph();
            editor.Type("Body text");
            Dispatcher.UIThread.RunJobs();

            await Run("folio.file.outlineToPresentation");
            Assert.NotSame(source, workspace.Active);
            Assert.True(workspace.Active!.IsModified);
            workspace.Activate(source);
            Dispatcher.UIThread.RunJobs();
            await Run("folio.file.abstract");
            Assert.NotSame(source, workspace.Active);
            Assert.True(workspace.Active!.IsModified);

            await Run("shell.file.new.documents");
            var torn = workspace.Active!;
            var second = Assert.IsType<ShellWindow>(provider.GetRequiredService<IShellWindowHost>().TearOff(torn, new PixelPoint(60, 60)));
            Dispatcher.UIThread.RunJobs();
            primary.Activate();
            Dispatcher.UIThread.RunJobs();
            var status = provider.GetRequiredService<IStatusBarService>();
            var words = status.Segments.Single(segment => segment.Id == FolioWordStatus.SegmentId);
            var before = status.StateIn(second, words).Text;

            Assert.IsType<FolioView>(torn.View).Editor.Type("one two three");
            Dispatcher.UIThread.RunJobs();

            var after = status.StateIn(second, words).Text;
            Assert.NotEqual(before, after);
            Assert.Contains("3", after, StringComparison.Ordinal);
            Assert.True(provider.GetRequiredService<IShellWindowHost>().MoveTo(torn, primary, -1));
            Dispatcher.UIThread.RunJobs();
            foreach (var shown in new[] { source, torn, source })
            {
                workspace.Activate(shown);
                Dispatcher.UIThread.RunJobs();
                Assert.True(status.IsShownIn(primary, words));
            }
        }
        finally
        {
            foreach (var document in workspace.Documents.ToList()) workspace.Close(document);
            Dispatcher.UIThread.RunJobs();
            primary.Close();
            Dispatcher.UIThread.RunJobs();
            await provider.DisposeAsync();
            Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
            if (Directory.Exists(dataHome)) Directory.Delete(dataHome, recursive: true);
        }
    }, CancellationToken.None);
}
