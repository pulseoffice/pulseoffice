using System.Text.Json.Nodes;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Security;
using PulseOffice.Agent.Tools;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round359AgentConfirmationQueueTests
{
    private sealed class HeldConfirmation : IAgentConfirmation
    {
        public List<TaskCompletionSource<bool>> Open { get; } = [];

        public Task<bool> ConfirmAsync(AgentConfirmationRequest request, CancellationToken ct)
        {
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Open.Add(answer);
            return answer.Task;
        }
    }

    private sealed class ConfirmedTool : AgentTool
    {
        public override string Name => "confirmed";

        public override string Description => "confirmed";

        public override AgentAccessLevel Access => AgentAccessLevel.Edit;

        public override JsonObject InputSchema() => new();

        public override Task<AgentConfirmationNeed?> ConfirmationAsync(AgentArguments arguments, CancellationToken ct) =>
            Task.FromResult<AgentConfirmationNeed?>(new AgentConfirmationNeed(AgentConfirmationKind.Overwrite, "file"));

        public override Task<AgentToolResult> InvokeAsync(AgentArguments arguments, CancellationToken ct) => Task.FromResult(AgentToolResult.Text("done"));
    }

    [Fact]
    public async Task A_second_confirmation_waits_until_the_first_call_has_finished()
    {
        var confirmation = new HeldConfirmation();
        var invoker = new AgentToolInvoker(new FakePreferences(), confirmation, new MemoryLog(), TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentToolInvoker>.Instance);
        var tool = new ConfirmedTool();

        var first = invoker.InvokeAsync(tool, [], "test", CancellationToken.None);
        var second = invoker.InvokeAsync(tool, [], "test", CancellationToken.None);
        await Task.Yield();

        Assert.Single(confirmation.Open);
        confirmation.Open[0].SetResult(true);
        Assert.False((await first).IsError);
        while (confirmation.Open.Count < 2) await Task.Yield();
        confirmation.Open[1].SetResult(true);
        Assert.False((await second).IsError);
    }
}
