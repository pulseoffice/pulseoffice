using Avalonia.Automation.Peers;
using Avalonia.Controls;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round361DocumentTabListTests
{
    [Fact]
    public void Document_tabs_are_a_tab_list_whose_tabs_switch_documents()
    {
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "one", new Panel(), new PulseOffice.Document.Commands.UndoStack()));
        workspace.Open(new OpenDocument(ModuleKind.Sheets, "two", new Panel(), new PulseOffice.Document.Commands.UndoStack()));
        var view = new DocumentTabsView(workspace, new TextCatalog(UiLanguage.English));

        var peer = ControlAutomationPeer.CreatePeerForElement(view);
        Assert.Equal(AutomationControlType.Tab, peer.GetAutomationControlType());
        var tabs = peer.GetChildren();
        Assert.Equal(["one", "two"], tabs.Select(tab => tab.GetName()));

        ((Avalonia.Automation.Provider.ISelectionItemProvider)tabs[0]).Select();
        Assert.Same(workspace.Documents[0], workspace.Active);
    }
}
