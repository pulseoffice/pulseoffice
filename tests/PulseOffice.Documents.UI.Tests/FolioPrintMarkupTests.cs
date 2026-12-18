using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioPrintMarkupTests
{
    [Fact]
    public Task Printing_without_markup_builds_from_a_copy_and_leaves_the_screen_markup_alone() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Document.Changes.IsRecording = true;
        scene.Type("tracked");
        scene.Document.Changes.IsRecording = false;
        var open = new PulseOffice.Shell.OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "Folio1", scene.View, scene.History) { Model = scene.Document };
        var operations = scene.Services.GetServices<PulseOffice.Shell.IDocumentOperations>().Single(candidate => candidate.Module == PulseOffice.Foundation.Modules.ModuleKind.Documents);

        Assert.True(operations.SupportsPrintMarkup(open));
        Assert.True(operations.PrintMarkupByDefault(open));
        var plain = operations.BuildPrintable(open, new PrintContent(0, false, false) { Markup = false });

        Assert.NotNull(plain);
        Assert.True(plain.PageCount > 0);
        Assert.True(scene.Document.Changes.ShowChanges);
    }, CancellationToken.None);
}
