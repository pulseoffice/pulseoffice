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

public sealed class Round369ScriptableCommandPolicyTests
{
    [Fact]
    public void A_command_that_reaches_outside_its_document_is_refused_whatever_its_name()
    {
        var album = new CommandDefinition { Id = new CommandId("deck.insert.photoAlbum"), ReachesOutsideDocument = true, Execute = (_, _) => Task.CompletedTask };

        Assert.False(new ScriptableCommandPolicy().Allows(album));
        Assert.True(new ScriptableCommandPolicy().Allows(album with { ReachesOutsideDocument = false }));
    }

    [Fact]
    public void A_name_alone_no_longer_decides_refusal()
    {
        var closePath = new CommandDefinition { Id = new CommandId("deck.draw.point.close"), Execute = (_, _) => Task.CompletedTask };

        Assert.True(new ScriptableCommandPolicy().Allows(closePath));
    }
}
