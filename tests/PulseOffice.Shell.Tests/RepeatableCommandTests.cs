using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class RepeatableCommandTests
{
    private static CommandDefinition Command(string id, bool outsideHistory = false) =>
        new() { Id = new CommandId(id), OutsideHistory = outsideHistory, Execute = (_, _) => Task.CompletedTask };

    [Theory]
    [InlineData("shell.file.open")]
    [InlineData("folio.view.ruler")]
    [InlineData("deck.zoom.in")]
    [InlineData("ledger.print.preview")]
    [InlineData("shell.edit.repeat")]
    [InlineData("shell.edit.undo")]
    public void File_view_and_history_commands_are_not_repeatable(string id) =>
        Assert.False(CommandExecutor.IsRepeatable(Command(id)));

    [Theory]
    [InlineData("folio.format.italic")]
    [InlineData("ledger.format.bold")]
    [InlineData("deck.slide.new")]
    public void Editing_commands_are_repeatable(string id) =>
        Assert.True(CommandExecutor.IsRepeatable(Command(id)));

    [Fact]
    public void Commands_outside_the_history_are_not_repeatable() =>
        Assert.False(CommandExecutor.IsRepeatable(Command("ledger.sheet.protect", outsideHistory: true)));
}
