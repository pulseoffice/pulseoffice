using Avalonia.Controls;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.References;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class BatteryU1PanelScopeTests
{
    private sealed class Panel : ISidePanelHost
    {
        private readonly List<string> _pages = [];

        public bool IsOpen => false;

        public IReadOnlyList<string> Pages => _pages;

        public event EventHandler? Changed { add { } remove { } }

        public void Register(SidePanelPage page)
        {
            _pages.Remove(page.Key);
            _pages.Add(page.Key);
        }

        public void Unregister(string key) => _pages.Remove(key);

        public void Show(string key) { }

        public void Toggle() { }

        public void Close() { }
    }

    private sealed class NoDialogs : IDialogService, IDialogCollapse
    {
        public bool IsDialogOpen => false;
        public bool IsCollapsed => false;
        public string? TopDialogTitle => null;

        public event EventHandler? CollapsedChanged { add { } remove { } }

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult<TResult?>(default);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }

        public IDisposable Collapse(Control bar, Action interrupted) => throw new NotSupportedException();
    }

    private static OpenDocument Document(ModuleKind module) =>
        new(module, module.ToString(), new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack());

    [Fact]
    public void A_page_registered_for_one_document_leaves_when_another_document_becomes_active()
    {
        var workspace = new DocumentWorkspace();
        var dialogs = new NoDialogs();
        var panel = new Panel();
        var host = new FocusedSidePanelHost(new ShellWindowFocus(new ShellWindowScope(workspace, dialogs, dialogs, panel)));
        host.Register(new SidePanelPage("navigator", () => new Avalonia.Controls.Panel()));
        var sheet = Document(ModuleKind.Sheets);
        workspace.Open(sheet);
        host.Register(new SidePanelPage("conditionalRules", () => new Avalonia.Controls.Panel()));

        workspace.Open(Document(ModuleKind.Presentations));

        Assert.Equal(new[] { "navigator" }, panel.Pages);
    }

    [Fact]
    public void Contextual_segments_of_another_module_are_not_shown()
    {
        using var service = new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), new NotificationHistory(TimeProvider.System));
        IStatusBarService status = service;
        var deck = status.Register("deck.slide", StatusSegmentKind.Contextual, ModuleKind.Presentations);
        deck.Text = "Slide 1 of 1";

        status.ActiveModule = ModuleKind.Presentations;
        Assert.True(status.IsShown(deck));
        status.ActiveModule = ModuleKind.Documents;
        Assert.False(status.IsShown(deck));
    }
}
