using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioSpecialNoteTests
{
    [Fact]
    public Task Ticking_custom_mark_with_the_prefilled_value_uses_that_mark() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        var command = new FolioFieldCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), new CustomMarkForms(),
                scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(), scene.Services.GetRequiredService<PulseOffice.Documents.Fields.IFieldEditing>(), null!,
                scene.Services.GetRequiredService<PulseOffice.Documents.UI.Editing.IFolioFieldRefresh>(), null!, null!, new FolioFieldCatalog(), null!, null!, null!, null!, null!)
            .GetCommands().Single(definition => definition.Id.Value == "folio.insert.footnoteDialog");

        command.Execute(new CommandContext(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen), CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal("*", Assert.Single(scene.Document.Notes.All).Citation);
    }, CancellationToken.None);

    private sealed class CustomMarkForms : IFolioForms
    {
        public Task<IReadOnlyDictionary<string, object>?> AskAsync(string titleKey, string explanationKey, IReadOnlyList<FormField> fields, CancellationToken ct, double width = 460) =>
            Task.FromResult<IReadOnlyDictionary<string, object>?>(fields.ToDictionary(field => field.Key, field => field switch
            {
                CheckField => (object)true,
                ChoiceField choice => choice.Initial,
                TextField text => text.Initial,
                _ => string.Empty,
            }));
    }
}
