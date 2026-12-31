using PulseOffice.Testing;
using Avalonia.Input;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Settings;
using PulseOffice.Text.Spelling;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DeckFirstKeyTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-first-key-" + Guid.NewGuid().ToString("N"));

    public DeckFirstKeyTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        PulseOffice.Testing.TestDataHome.Restore();
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Shell(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public DeckTarget Target => provider.GetRequiredService<IActiveDeckContext>().Target!;

        public DeckView View => (DeckView)provider.GetRequiredService<IDocumentWorkspace>().Active!.View;

        public CommandDefinition Command(string id) => registry.Find(new CommandId(id))!;

        public Window Window => window;

        public Slide Slide => Target.CurrentSlide()!;

        public SlideView Canvas => View.GetVisualDescendants().OfType<SlideView>().First(view => view.Editable && view.IsEffectivelyVisible);

        public async Task Run(string id)
        {
            var command = Command(id);
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            Assert.True(command.EnabledWhen!(workspace.Context), id);
            await command.Execute(workspace.Context, CancellationToken.None);
            Settle();
        }

        public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, null);
            Settle();
        }

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public async ValueTask DisposeAsync()
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }

    private readonly SlowDictionaries _dictionaries = new();

    private sealed class SlowDictionaries : ISpellDictionaryProvider
    {
        private static readonly TimeSpan Cost = TimeSpan.FromMilliseconds(700);

        private readonly ManualResetEventSlim _never = new();

        private volatile bool _ready = true;

        public IReadOnlyList<LanguageTag> Available => [LanguageTag.Parse("en-US")];

        public int Loads { get; private set; }

        public ISpellDictionary? For(LanguageTag language)
        {
            if (_ready) return null;
            _never.Wait(Cost);
            Loads++;
            _ready = true;
            return null;
        }

        public bool IsReady(LanguageTag language) => _ready;

        public void Refresh() => _ready = false;
    }

    private async Task<Shell> Open(bool inspector = true)
    {
        var services = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable());
        services.AddSingleton<ISpellDictionaryProvider>(_dictionaries);
        var provider = services.BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<ISettingsService>().Set(DeckPaneSettings.InspectorOpen, inspector);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
        Dispatcher.UIThread.RunJobs();
        return new Shell(provider, registry, window);
    }

    [Fact]
    public Task The_first_key_does_not_wait_for_the_spelling_dictionary() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        TimeSpan FirstKey(int index)
        {
            shell.Canvas.EnsureSelected(shell.Slide.Elements.OfType<TextElement>().ElementAt(index));
            shell.Canvas.Focus();
            shell.Settle();
            var time = new GrowthCheck().Time(() =>
            {
                shell.Window.KeyTextInput("a");
                shell.Settle();
                shell.Window.CaptureRenderedFrame();
            });
            shell.Press(Key.Escape);
            return time;
        }

        FirstKey(0);
        var ready = FirstKey(1);
        _dictionaries.Refresh();
        var loading = FirstKey(0);

        new GrowthCheck(TimeSpan.FromMilliseconds(100), 3).Bounded(ready, loading, 1, $"{ready} with the dictionary at hand, {loading} while it loads");
        Assert.True(SpinWait.SpinUntil(() => _dictionaries.Loads == 1, TimeSpan.FromSeconds(10)));
    }, TestContext.Current.CancellationToken);
}
