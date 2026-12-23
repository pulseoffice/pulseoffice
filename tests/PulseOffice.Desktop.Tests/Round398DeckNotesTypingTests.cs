using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations.UI;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round398DeckNotesTypingTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(TestTemp.Root, "pulseoffice-round398-" + Guid.NewGuid().ToString("N"));

    public Round398DeckNotesTypingTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task Accented_text_typed_in_the_notes_is_stored_without_refreshing_the_whole_deck_view() => _session.Dispatch(async () =>
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        await using var _ = provider;
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var context = provider.GetRequiredService<IActiveDeckContext>();
            var target = context.Target!;
            target.Options.ToggleNotesPane();
            Dispatcher.UIThread.RunJobs();
            var slide = target.CurrentSlide()!;
            var pane = window.GetVisualDescendants().OfType<DeckNotesPane>().First(each => each.IsVisible);
            pane.Box.Focus();
            Dispatcher.UIThread.RunJobs();
            var deckChanges = 0;
            target.Deck.Changed += (_, _) => deckChanges++;

            foreach (var typed in "città è perché") window.KeyTextInput(typed.ToString());
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("città è perché", slide.NotesText.PlainText);
            Assert.Equal(0, deckChanges);
            Assert.True(registry.Find(new CommandId("shell.edit.undo"))!.EnabledWhen?.Invoke(workspace.Context) ?? true);

            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.edit.undo"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("città è ", slide.NotesText.PlainText);
            Assert.Equal("città è ", pane.Box.Text);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
