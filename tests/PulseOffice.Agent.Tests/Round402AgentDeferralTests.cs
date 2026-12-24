using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Agent.Transport;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round402AgentDeferralTests
{
    [Fact]
    public async Task A_switched_off_agent_never_builds_its_server()
    {
        var built = 0;
        var controller = new AgentServerController(new FakePreferences { Enabled = false }, () =>
        {
            built++;
            throw new InvalidOperationException("The server must not be built while the agent is off.");
        }, NullLogger<AgentServerController>.Instance);

        controller.Start();
        await controller.Settled;

        Assert.Equal(0, built);
    }
}
