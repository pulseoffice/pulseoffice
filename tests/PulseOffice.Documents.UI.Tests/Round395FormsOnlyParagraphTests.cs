using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Controls;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round395FormsOnlyParagraphTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    [Fact]
    public Task Paragraph_commands_are_disabled_inside_an_inline_form_control() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Nome:  fine");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.PlaceCaret(new DocumentPosition(id, 6), false);
        var controls = new FolioContentControls(
            new AnsweringForms(new Dictionary<string, object> { ["placeholder"] = "Scrivi qui" }),
            scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            null!,
            scene.Services.GetRequiredService<IFolioImages>(),
            scene.Services.GetRequiredService<FolioControlServices>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<FolioContentControls>.Instance,
            System.Reflection.DispatchProxy.Create<IFolioChoiceList, NoChoiceListProxy>());
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.PlainText, CancellationToken.None).GetAwaiter().GetResult());
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.Forms, null);
        var commands = new FolioParagraphCommands(scene.Services.GetRequiredService<IActiveFolioContext>()).GetCommands().ToList();
        var center = commands.Single(command => command.Id.Value == "folio.paragraph.alignCenter");
        var span = scene.Services.GetRequiredService<IContentControlCatalog>().All(scene.Document).Single();

        scene.Editor.PlaceCaret(new DocumentPosition(span.Start.ParagraphId, span.Start.Offset + 1), false);

        Assert.True(scene.Editor.Gate.FillsForm());
        Assert.False(center.EnabledWhen!(Open));
        Assert.Equal("folio.protect.formsOnly.unavailable", center.UnavailableReasonKeyWhen!(Open));
    }, CancellationToken.None);
}
