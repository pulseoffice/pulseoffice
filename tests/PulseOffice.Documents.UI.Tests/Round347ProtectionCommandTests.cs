using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round347ProtectionCommandTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static bool Enabled(IEnumerable<CommandDefinition> commands, string id) =>
        commands.Single(command => command.Id.Value == id).EnabledWhen?.Invoke(Context) != false;

    [Fact]
    public Task Comments_only_protection_disables_editing_commands_and_keeps_comments() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        scene.Editor.SelectAll();
        var active = scene.Services.GetRequiredService<IActiveFolioContext>();
        var edit = new FolioEditCommands(active).GetCommands().ToList();
        var insert = new FolioInsertCommands(active, null!, null!, null!, null!, null!, null!, null!, null!, null!, new PulseOffice.Foundation.Identity.SystemUserIdentity(), null!, null!).GetCommands().ToList();
        Assert.True(Enabled(edit, "folio.format.bold"));

        scene.Document.Protection = new DocumentProtection(DocumentRestriction.Comments, null);

        Assert.False(Enabled(edit, "folio.format.bold"));
        Assert.False(Enabled(edit, "folio.clipboard.paste"));
        Assert.False(Enabled(edit, "folio.clipboard.cut"));
        Assert.True(Enabled(edit, "folio.clipboard.copy"));
        Assert.True(Enabled(insert, "folio.insert.comment"));
    }, CancellationToken.None);

    [Fact]
    public Task Whole_document_protection_is_reported_as_such() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.Comments, null);
        var verdicts = new List<EditVerdict>();
        scene.Editor.Refused += (_, verdict) => verdicts.Add(verdict);

        scene.Type("x");

        Assert.Contains(EditVerdict.ProtectedDocument, verdicts);
    }, CancellationToken.None);

    [Fact]
    public void Whole_document_protection_has_its_own_message()
    {
        var catalog = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

        Assert.NotEqual(catalog["folio.protect.blocked"], catalog["folio.protect.documentBlocked"]);
        Assert.True(catalog.Contains("folio.protect.documentBlocked"));
    }
}
