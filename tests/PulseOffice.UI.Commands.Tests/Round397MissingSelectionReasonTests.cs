using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round397MissingSelectionReasonTests
{
    [Theory]
    [InlineData(SelectionKind.Table, "palette.unavailable.needsTable")]
    [InlineData(SelectionKind.Chart, "palette.unavailable.needsChart")]
    [InlineData(SelectionKind.Image, "palette.unavailable.needsImage")]
    [InlineData(SelectionKind.AnyObject, "palette.unavailable.needsObject")]
    [InlineData(SelectionKind.AnyCell, "palette.unavailable.selection")]
    public void A_missing_selection_names_what_to_select(SelectionKind required, string key)
    {
        var texts = new FakeTextCatalog();
        texts.Add(key, key);
        var registry = new CommandRegistry(texts);
        var command = new CommandDefinition { Id = new CommandId("folio.table.selectTable"), RequiredSelection = required, Execute = (_, _) => Task.CompletedTask };

        var reason = registry.UnavailableReasonOf(command, new CommandContext(ModuleKind.Documents, SelectionKind.TextCaret, DocumentState.DocumentOpen));

        Assert.Equal(key, reason);
    }
}
