using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Pages;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round363LandscapeBreakTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public Task A_landscape_break_works_in_a_document_without_a_landscape_style() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Document.Styles.Page.Remove(DefaultStyleNames.Landscape);
        var commands = new FolioBreakCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), null!, null!,
            scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(), null!,
            landscapes: scene.Services.GetRequiredService<ILandscapePageStyles>()).GetCommands().ToList();
        var command = commands.Single(item => item.Id.Value == "folio.insert.landscapeBreak");

        Assert.True(command.EnabledWhen!(Open));
        command.Execute(Open, CancellationToken.None).GetAwaiter().GetResult();

        var started = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single(paragraph => paragraph.Content.PageStyleName is not null);
        Assert.Equal(PageOrientation.Landscape, scene.Document.Styles.Page.Find(started.Content.PageStyleName!)!.Orientation);
        scene.History.Undo();
        Assert.DoesNotContain(scene.Document.Styles.Page.All, style => style.Orientation == PageOrientation.Landscape);
    }, CancellationToken.None);
}
