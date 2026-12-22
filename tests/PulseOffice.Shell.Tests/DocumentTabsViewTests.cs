using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class DocumentTabsViewTests
{
    [Fact]
    public void Il_pulsante_di_chiusura_di_una_scheda_ha_un_nome_accessibile_col_titolo()
    {
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "lettera", new Panel(), new PulseOffice.Document.Commands.UndoStack()));

        var view = new DocumentTabsView(workspace, new TextCatalog(UiLanguage.Italian));

        var close = Assert.Single(view.GetLogicalDescendants().OfType<Button>(), button => button is not PulseOffice.UI.Controls.GlyphButton);
        Assert.Equal("Chiudi «lettera»", AutomationProperties.GetName(close));
    }

    [Fact]
    public void A_refresh_that_changes_nothing_keeps_the_tabs_so_a_press_during_window_activation_still_hits_one()
    {
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "one", new Panel(), new PulseOffice.Document.Commands.UndoStack()));
        workspace.Open(new OpenDocument(ModuleKind.Documents, "two", new Panel(), new PulseOffice.Document.Commands.UndoStack()));
        var view = new DocumentTabsView(workspace, new TextCatalog(UiLanguage.English));
        Border[] Tabs() => [.. view.GetLogicalDescendants().OfType<Border>().Where(border => border.ContextMenu is not null)];
        var before = Tabs();

        view.Refresh();

        Assert.Equal(before, Tabs());
        workspace.Activate(workspace.Documents[0]);
        Assert.NotEqual(before, Tabs());
    }
}
