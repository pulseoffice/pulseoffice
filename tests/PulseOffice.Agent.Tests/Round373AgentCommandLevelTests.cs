using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round373AgentCommandLevelTests
{
    private readonly AgentCommandPolicy _policy = new();

    [Fact]
    public void A_command_that_reaches_outside_the_document_needs_the_files_level_and_a_confirmation()
    {
        var compare = new AgentCommandInfo("ledger.edit.compare", "Compare", null, "Edit", "edit", ModuleKind.Sheets, true, ReachesOutsideDocument: true);

        Assert.Equal(AgentAccessLevel.Files, _policy.AccessOf(compare));
        Assert.Equal(AgentConfirmationKind.FileAccess, _policy.ConfirmationOf(compare));
    }

    [Fact]
    public void The_identifier_alone_no_longer_decides_the_level()
    {
        var unflagged = new AgentCommandInfo("folio.view.printLayout", "Print Layout", null, "View", "view", ModuleKind.Documents, true);

        Assert.Equal(AgentAccessLevel.Edit, _policy.AccessOf(unflagged));
        Assert.Null(_policy.ConfirmationOf(unflagged));
    }
}
