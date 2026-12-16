using PulseOffice.Documents.Clipboard;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Panels;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioAutoTextActionsTests
{
    private sealed class EmptyLibrary : PulseOffice.Documents.UI.Commands.IAutoTextLibrary
    {
        public IReadOnlyList<string> Names => [];

        public IReadOnlyList<PulseOffice.Documents.UI.Commands.AutoTextEntry> Entries => [];

        public bool Save(string name, DocumentFragment fragment) => false;

        public bool Save(string name, DocumentFragment fragment, string? category) => false;

        public DocumentFragment? Load(string name) => null;

        public bool Delete(string name) => false;

        public bool Rename(string name, string newName, string? category) => false;
    }

    [Fact]
    public Task Selecting_text_while_the_panel_is_open_enables_new_from_selection() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("p1", "Gentile cliente")]));
        var source = new FolioAutoTextSource(scene.Services.GetRequiredService<IActiveFolioContext>(), new EmptyLibrary(), null!, null!, null!,
            scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>());
        using var model = new ListPanelModel(source);
        model.Attach();
        var raised = 0;
        model.ActionsChanged += (_, _) => raised++;
        Assert.False(source.CanAct(ListPanelActions.New, null));

        scene.Editor.Select(new DocumentPosition("p1", 0), new DocumentPosition("p1", 7));

        Assert.True(raised > 0);
        Assert.True(source.CanAct(ListPanelActions.New, null));
    }, CancellationToken.None);
}
