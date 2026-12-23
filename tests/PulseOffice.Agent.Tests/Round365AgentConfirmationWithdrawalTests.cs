using System.Text.Json.Nodes;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Security;
using PulseOffice.Agent.Tools;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round365AgentConfirmationWithdrawalTests
{
    private sealed class WithdrawableConfirmation : IAgentConfirmation
    {
        public List<TaskCompletionSource<bool>> Open { get; } = [];

        public Task<bool> ConfirmAsync(AgentConfirmationRequest request, CancellationToken ct)
        {
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ct.Register(() => answer.TrySetResult(false));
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

    private static AgentToolInvoker Invoker(IAgentConfirmation confirmation, TimeSpan lifetime) =>
        new(new FakePreferences(), confirmation, new MemoryLog(), TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentToolInvoker>.Instance,
            new EnglishLevelRefusal(),
            new AgentLimits { ConfirmationLifetime = lifetime });

    [Fact]
    public async Task A_repeated_call_withdraws_the_confirmation_its_client_gave_up_on()
    {
        var confirmation = new WithdrawableConfirmation();
        var invoker = Invoker(confirmation, TimeSpan.FromMinutes(5));
        var tool = new ConfirmedTool();

        var abandoned = invoker.InvokeAsync(tool, new JsonObject { ["path"] = "a" }, "test", CancellationToken.None);
        var retried = invoker.InvokeAsync(tool, new JsonObject { ["path"] = "a" }, "test", CancellationToken.None);

        var first = await abandoned;
        Assert.True(first.IsError);
        while (confirmation.Open.Count < 2) await Task.Yield();
        confirmation.Open[1].SetResult(true);
        Assert.False((await retried).IsError);
    }

    [Fact]
    public async Task An_unanswered_confirmation_is_withdrawn_after_its_lifetime()
    {
        var invoker = Invoker(new WithdrawableConfirmation(), TimeSpan.FromMilliseconds(1));

        var result = await invoker.InvokeAsync(new ConfirmedTool(), [], "test", CancellationToken.None);

        Assert.True(result.IsError);
    }
}
