using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round384AnimationPaneFollowsGalleryTests(HeadlessDesktopSession headless) : IDisposable
{
    private readonly UiThreadSession _session = headless.Session;
    private readonly string _dataHome = SetDataHome(Path.Combine(TestTemp.Root, "pulseoffice-r384-" + Guid.NewGuid().ToString("N")));

    private static string SetDataHome(string path)
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, path);
        return path;
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task The_pane_selects_the_effect_the_gallery_adds_to_the_selected_object() => _session.Dispatch(async () =>
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<ISettingsService>().Set(DeckPaneSettings.InspectorOpen, true);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            var target = provider.GetRequiredService<IActiveDeckContext>().Target!;
            var gallery = registry.Find(new CommandId("deck.anim.gallery"))!;
            var slide = target.CurrentSlide()!;
            var texts = slide.Elements.OfType<TextElement>().ToList();
            Assert.True(texts.Count >= 2);

            target.Select([texts[0]]);
            await gallery.Execute(CommandContext.Empty with { Argument = "Entrance:blinds" }, CancellationToken.None);
            Dispatcher.UIThread.RunJobs();
            target.Select([texts[1]]);
            Dispatcher.UIThread.RunJobs();
            await gallery.Execute(CommandContext.Empty with { Argument = "Entrance:checkerboard" }, CancellationToken.None);
            Dispatcher.UIThread.RunJobs();

            var added = slide.Animations.Single(effect => effect.TargetId == texts[1].Id);
            Assert.Equal(added.Id, ((DeckView)workspace.Active!.View).AnimationPanelPane!.SelectedId);
        }
        finally
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }, CancellationToken.None);
}
