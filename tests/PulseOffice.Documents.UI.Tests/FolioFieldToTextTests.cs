using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFieldToTextTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static FolioScene StaleDateScene() => new(document => document.Body.Replace(
    [
        new ParagraphBlock("p1", new TextParagraph("Pag 9 del 01/01/2000") { Runs =
        [
            new TextRun("Pag "),
            new TextRun("9") { Field = TextFieldKind.PageNumber },
            new TextRun(" del "),
            new TextRun("01/01/2000") { Field = TextFieldKind.Date },
        ] }),
    ]));

    private static CommandDefinition Command(FolioScene scene, string id) =>
        new FolioFieldCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), null!, null!, scene.Services.GetRequiredService<PulseOffice.Documents.Fields.IFieldEditing>(), null!,
            scene.Services.GetRequiredService<PulseOffice.Documents.UI.Editing.IFolioFieldRefresh>(), null!, null!, new FolioFieldCatalog(), null!, null!, null!, null!, null!).GetCommands().Single(command => command.Id.Value == id);

    private static IReadOnlyList<TextRun> Runs(FolioScene scene) => scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single().Content.Runs;

    [Fact]
    public Task Converting_a_page_field_writes_the_page_it_sits_on_not_the_cached_value() => FolioScene.Session.Dispatch(() =>
    {
        var scene = StaleDateScene();
        scene.Editor.PlaceCaret(new DocumentPosition("p1", 4), false);

        Command(scene, "folio.tools.fieldToText").Execute(Context, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal("1", Runs(scene)[1].Text);
        Assert.Equal(TextFieldKind.None, Runs(scene)[1].Field);
        Assert.Equal(TextFieldKind.Date, Runs(scene)[3].Field);
    }, CancellationToken.None);

    [Theory]
    [InlineData(4)]
    [InlineData(15)]
    [InlineData(20)]
    public Task Field_commands_act_on_the_field_under_the_caret(int offset) => FolioScene.Session.Dispatch(() =>
    {
        var scene = StaleDateScene();
        scene.Editor.PlaceCaret(new DocumentPosition("p1", offset), false);

        Assert.NotEqual(false, Command(scene, "folio.tools.updateField").EnabledWhen?.Invoke(Context));
        Assert.NotEqual(false, Command(scene, "folio.tools.fieldToText").EnabledWhen?.Invoke(Context));
    }, CancellationToken.None);
}
