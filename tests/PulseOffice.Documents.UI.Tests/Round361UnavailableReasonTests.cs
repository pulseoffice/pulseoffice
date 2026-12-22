using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round361UnavailableReasonTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public Task Sort_names_the_paragraph_selection_it_needs() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("p1", "b"), new ParagraphBlock("p2", "a")]));
        scene.Editor.PlaceCaret(new DocumentPosition("p1", 0), false);
        var sort = new FolioToolCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), scene.Services.GetRequiredService<FolioToolServices>())
            .GetCommands().Single(command => command.Id.Value == "folio.tools.sort");

        Assert.False(sort.IsEnabled(Open));
        Assert.Equal("folio.tools.sort.needsParagraphs", sort.UnavailableReasonKeyWhen!(Open));

        scene.Editor.Select(new DocumentPosition("p1", 0), new DocumentPosition("p2", 1));
        Assert.Null(sort.UnavailableReasonKeyWhen!(Open));
    }, CancellationToken.None);
}
