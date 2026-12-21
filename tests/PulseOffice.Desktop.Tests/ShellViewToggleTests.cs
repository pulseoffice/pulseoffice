using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShellViewToggleTests
{
    private sealed class Panel : ISidePanelHost
    {
        public bool IsOpen { get; private set; }

        public IReadOnlyList<string> Pages => [];

        public void Register(SidePanelPage page) { }

        public void Unregister(string key) { }

        public void Show(string key) => IsOpen = true;

        public void Toggle() => IsOpen = !IsOpen;

        public void Close() => IsOpen = false;

        public event EventHandler? Changed { add { } remove { } }
    }

    private static readonly string[] Dialogs = ["shell.view.toolbars", "shell.view.commandPalette"];

    [Fact]
    public async Task Every_view_toggle_shows_a_checked_state_that_follows_its_execution()
    {
        var texts = new TextCatalog(UiLanguage.English);
        var settings = new SettingsService([new ShellSettings()], [new InMemorySettingsStore(SettingScope.User)], texts, NullLogger<SettingsService>.Instance);
        var commands = new ShellInterfaceCommands(new Panel(), null!, null!, settings, null!, null!, null!, new DocumentWorkspace(), new FullScreenMode(), texts).GetCommands()
            .Where(command => command.Id.Value.StartsWith("shell.view.", StringComparison.Ordinal) && !Dialogs.Contains(command.Id.Value)
                && command.Id.Value != "shell.view.fullScreen")
            .ToList();
        var context = new CommandContext(ModuleKind.Sheets, default, DocumentState.DocumentOpen);

        Assert.Contains(commands, command => command.Id.Value == "shell.view.collapseRibbon" && command.DefaultGesture == "Ctrl+F1");
        foreach (var command in commands)
        {
            Assert.True(command.CheckedWhen is not null, command.Id.Value);
            var before = command.CheckedWhen!(context);
            await command.Execute(context, CancellationToken.None);
            Assert.True(before != command.CheckedWhen(context), command.Id.Value);
        }
        Assert.True(settings.Get<bool>(ShellSettingKeys.RibbonCollapsed));
    }
}
