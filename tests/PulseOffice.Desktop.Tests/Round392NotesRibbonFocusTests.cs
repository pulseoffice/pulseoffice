using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations.UI;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Ribbon;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round392NotesRibbonFocusTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-r392notes-" + Guid.NewGuid().ToString("N"));

    public Round392NotesRibbonFocusTests(HeadlessDesktopSession headless)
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
    public Task Clicking_the_bullets_button_lists_the_notes_and_keeps_the_caret_in_them() => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Width = 1600;
        window.Height = 1000;
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            var executor = provider.GetRequiredService<CommandExecutor>();
            await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            await executor.ExecuteAsync(registry.Find(new CommandId("deck.view.notesPane"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();

            var view = (DeckView)workspace.Active!.View;
            var pane = view.GetVisualDescendants().OfType<DeckNotesPane>().Single();
            pane.Box.Focus();
            pane.Box.Text = "uno";
            pane.Box.SelectionStart = pane.Box.SelectionEnd = 3;
            Dispatcher.UIThread.RunJobs();
            window.RefreshSurfaces();
            Dispatcher.UIThread.RunJobs();

            var slot = window.GetVisualDescendants().OfType<CommandSlot>().First(found => found.CommandId == "deck.paragraph.bullets");
            var centre = slot.TranslatePoint(new Point(slot.Bounds.Width / 2, slot.Bounds.Height / 2), window)!.Value;
            window.MouseDown(centre, MouseButton.Left);
            window.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();

            Assert.True(pane.Field.Text.Paragraphs[0].Bullet);
            Assert.True(pane.Box.IsKeyboardFocusWithin);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
