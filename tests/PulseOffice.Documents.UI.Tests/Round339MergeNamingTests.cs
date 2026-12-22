using PulseOffice.Document.Commands;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round339MergeNamingTests
{
    [Fact]
    public Task An_unsaved_letter_lends_its_tab_title_to_the_merged_document() => FolioScene.Session.Dispatch(() =>
    {
        var template = new TextDocument();
        var workspace = new DocumentWorkspace();
        workspace.Open(new OpenDocument(ModuleKind.Documents, "Folio1", new Avalonia.Controls.Panel(), new UndoStack()) { Model = template });

        Assert.Equal("Folio1", new FolioMergeNaming(workspace, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)).Stem(template));
    }, CancellationToken.None);
}
