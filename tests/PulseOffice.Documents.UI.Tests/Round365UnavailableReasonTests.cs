using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Commenting;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round365UnavailableReasonTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public Task Table_and_comment_commands_name_what_they_need() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock("p1", "testo")]));
        scene.Editor.PlaceCaret(new DocumentPosition("p1", 0), false);
        var services = scene.Services;
        var active = services.GetRequiredService<IActiveFolioContext>();
        var tables = new FolioTableCommands(active, services.GetRequiredService<FolioTableEditing>(), null!, null!, services.GetRequiredService<IFolioTableLooks>(),
            new PulseOffice.Document.Tables.TableStylePresets(), null!, null!, null!);
        var review = new FolioReviewCommands(active, null!, null!, null!, null!, null!, null!,
            services.GetRequiredService<IProtectionKeys>(), services.GetRequiredService<IEditGuard>(), services.GetRequiredService<ICommentAnchors>(),
            services.GetRequiredService<ICommentEditing>(), null!, null!, null!, null!, null!, null!, null!, null!,
            services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(), null!, null!);
        var commands = tables.GetCommands().Concat(review.GetCommands()).ToDictionary(command => command.Id.Value);

        Assert.Equal("folio.table.needsTable", commands["folio.table.sort"].UnavailableReasonKeyWhen!(Open));
        Assert.Equal("folio.comment.none", commands["folio.comment.delete"].UnavailableReasonKeyWhen!(Open));
        Assert.Equal("folio.comment.none", commands["folio.comment.next"].UnavailableReasonKeyWhen!(Open));
    }, CancellationToken.None);
}
