using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round185ScriptableCommandTests
{
    [Fact]
    public void A_command_that_runs_the_document_queries_cannot_be_run_from_a_macro()
    {
        var pivotRefresh = new CommandDefinition
        {
            Id = new CommandId("ledger.data.pivotRefresh"),
            RunsDocumentQueries = true,
            Execute = (_, _) => Task.CompletedTask,
        };

        Assert.False(new ScriptableCommandPolicy().Allows(pivotRefresh));
    }
}

public sealed class Round365ScriptableCommandPolicyTests
{
    [Theory]
    [InlineData("shell.window.nextDocument")]
    [InlineData("shell.window.new")]
    [InlineData("shell.help.checkUpdates")]
    [InlineData("shell.tools.options")]
    [InlineData("ledger.object.openPackaged")]
    [InlineData("deck.image.externalEdit")]
    [InlineData("ledger.image.save")]
    [InlineData("ledger.insert.objectFile")]
    [InlineData("ledger.clipboard.paste")]
    [InlineData("data.import.text")]
    [InlineData("ledger.view.gridlines")]
    public void Only_content_commands_of_a_module_are_allowed(string command) =>
        Assert.False(new ScriptableCommandPolicy().Allows(new CommandId(command)));

    [Theory]
    [InlineData("ledger.format.bold")]
    [InlineData("folio.insert.pageBreak")]
    [InlineData("deck.slide.add")]
    [InlineData("shell.edit.undo")]
    public void Content_commands_are_allowed(string command) =>
        Assert.True(new ScriptableCommandPolicy().Allows(new CommandId(command)));
}
