using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class NewDocumentNamesTests
{
    private static OpenDocument Document(string title) =>
        new(ModuleKind.Sheets, title, new Avalonia.Controls.Panel(), new UndoStack());

    private static ShellWindowScope Scope()
    {
        var dialogs = new DialogHost();
        return new ShellWindowScope(new DocumentWorkspace(), dialogs, dialogs);
    }

    [Fact]
    public void A_new_document_skips_the_names_open_in_every_window()
    {
        var (first, second) = (Scope(), Scope());
        var focus = new ShellWindowFocus(first);
        focus.Enter(second);
        first.Workspace.Open(Document("Ledger1"));
        second.Workspace.Open(Document("Ledger3"));
        var names = new NewDocumentNames(focus);

        Assert.Equal("Ledger2", names.Next("Ledger"));
        Assert.Equal("Ledger4", names.Next("Ledger"));
        Assert.Equal("Deck1", names.Next("Deck"));
    }
}
