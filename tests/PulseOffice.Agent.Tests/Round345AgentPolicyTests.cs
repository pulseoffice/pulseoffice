using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round345AgentPolicyTests
{
    [Fact]
    public void A_new_empty_document_needs_the_same_level_as_create_document()
    {
        var command = new AgentCommandInfo("shell.file.new.documents", "New", null, "File", "file", ModuleKind.Shell, true);

        Assert.Equal(AgentAccessLevel.Edit, new AgentCommandPolicy().AccessOf(command));
    }
}
