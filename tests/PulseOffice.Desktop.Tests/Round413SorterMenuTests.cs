using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round413SorterMenuTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(TestTemp.Root, "pulseoffice-round413-" + Guid.NewGuid().ToString("N"));

    public Round413SorterMenuTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class RecordingMenus : IContextMenuFactory
    {
        public List<string> Opened { get; } = [];

        public ContextMenu? Build(string root) => null;

        public bool Open(string root, Control host, Action? closed = null, IReadOnlyList<ContextMenuChoice>? leading = null)
        {
            Opened.Add(root);
            return true;
        }

        public bool OpenAt(string root, Control host, Rect anchor, Action? closed = null, IReadOnlyList<ContextMenuChoice>? leading = null)
        {
            Opened.Add(root);
            return true;
        }
    }

    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task A_right_click_in_the_slide_sorter_opens_the_slide_menu_and_does_not_pick_like_a_click() => _session.Dispatch(async () =>
    {
        var menus = new RecordingMenus();
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .AddSingleton<IContextMenuFactory>(menus)
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            async Task Run(string id)
            {
                var workspace = provider.GetRequiredService<IDocumentWorkspace>();
                await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(id))!, workspace.Context);
                Settle(window);
            }

            await Run("shell.file.new.presentations");
            var target = provider.GetRequiredService<IActiveDeckContext>().Target!;
            target.Actions.AddSlide(SlideLayout.Blank, 1);
            target.Actions.AddSlide(SlideLayout.Blank, 2);
            target.GoToSlide(0);
            await Run("deck.view.sorter");

            var tiles = window.GetVisualDescendants().OfType<SlideView>().Where(view => view.IsEffectivelyVisible && view.Bounds.Width > 0).ToList();
            var third = tiles.Single(view => ReferenceEquals(view.Slide, target.Deck.Slides[2]));
            var center = third.TranslatePoint(new Point(third.Bounds.Width / 2, third.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Right);
            window.MouseUp(center, MouseButton.Right);
            Settle(window);

            Assert.Equal(["slide"], menus.Opened);
            Assert.Same(target.Deck.Slides[2], target.CurrentSlide());
        }
        finally
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }, TestContext.Current.CancellationToken);
}
