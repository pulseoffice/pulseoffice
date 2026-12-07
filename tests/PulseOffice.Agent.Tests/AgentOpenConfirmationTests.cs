using System.Text.Json.Nodes;
using PulseOffice.Agent.Security;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class AgentOpenConfirmationTests
{
    [Fact]
    public async Task Opening_a_file_asks_to_confirm_the_read_and_a_refusal_opens_nothing()
    {
        var harness = new Harness();
        harness.Files.Existing.Add("/tmp/conti.ods");
        harness.Confirmation.Answer = false;

        Assert.True((await harness.CallAsync("open_document", new JsonObject { ["path"] = "/tmp/conti.ods" })).IsError);

        var asked = Assert.Single(harness.Confirmation.Asked);
        Assert.Equal(PulseOffice.Agent.Hosting.AgentConfirmationKind.FileRead, asked.Kind);
        Assert.Equal("/tmp/conti.ods", asked.Subject);
        Assert.Equal(AgentOperationOutcome.Declined, harness.Log.Recent[0].Outcome);
    }
}
