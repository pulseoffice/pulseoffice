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

public sealed class Round391FormsOnlyCommandTests
{
    private static readonly CommandContext Open = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static FolioContentControls Controls(FolioScene scene) => new(
        new AnsweringForms(new Dictionary<string, object> { ["placeholder"] = "Scrivi qui" }),
        scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
        null!,
        scene.Services.GetRequiredService<IFolioImages>(),
        scene.Services.GetRequiredService<FolioControlServices>(),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<FolioContentControls>.Instance,
        System.Reflection.DispatchProxy.Create<IFolioChoiceList, NoChoiceListProxy>());

    [Fact]
    public Task Commands_that_cannot_act_under_forms_only_protection_are_disabled_with_a_reason() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Nome:  fine");
        var id = scene.Editor.Caret.ParagraphId;
        scene.Editor.PlaceCaret(new DocumentPosition(id, 6), false);
        Assert.True(Controls(scene).InsertAsync(scene.Editor, ContentControlKind.PlainText, CancellationToken.None).GetAwaiter().GetResult());
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.Forms, null);
        var active = scene.Services.GetRequiredService<IActiveFolioContext>();
        var commands = new FolioBreakCommands(active, null!, null!, scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(), null!,
                landscapes: scene.Services.GetRequiredService<ILandscapePageStyles>()).GetCommands()
            .Concat(new FolioEditCommands(active).GetCommands()).ToList();
        CommandDefinition Command(string id) => commands.Single(command => command.Id.Value == id);
        var span = scene.Services.GetRequiredService<IContentControlCatalog>().All(scene.Document).Single();

        scene.Editor.PlaceCaret(new DocumentPosition(id, 1), false);
        Assert.False(Command("folio.clipboard.paste").EnabledWhen!(Open));
        Assert.Equal("folio.protect.formsOnly.unavailable", Command("folio.clipboard.paste").UnavailableReasonKeyWhen!(Open));

        scene.Editor.PlaceCaret(new DocumentPosition(span.Start.ParagraphId, span.Start.Offset + 1), false);
        Assert.True(Command("folio.clipboard.paste").EnabledWhen!(Open));
        Assert.False(Command("folio.insert.envelope").EnabledWhen!(Open));
        Assert.Equal("folio.protect.formsOnly.unavailable", Command("folio.insert.envelope").UnavailableReasonKeyWhen!(Open));
        Assert.True(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English).Contains("folio.protect.formsOnly.unavailable"));
    }, CancellationToken.None);
}
