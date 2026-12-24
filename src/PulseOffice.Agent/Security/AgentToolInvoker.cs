using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;

namespace PulseOffice.Agent.Security;

public interface IAgentToolInvoker
{
    bool IsAllowed(AgentTool tool);

    Task<AgentToolResult> InvokeAsync(AgentTool tool, JsonObject arguments, string client, CancellationToken ct);
}

public sealed class AgentToolInvoker(
    IAgentPreferences preferences,
    IAgentConfirmation confirmation,
    IAgentOperationLog log,
    TimeProvider time,
    ILogger<AgentToolInvoker> logger,
 IAgentLevelRefusal refusal,
    AgentLimits? limits = null) : IAgentToolInvoker
{
    private readonly Dictionary<string, CancellationTokenSource> _waiting = new(StringComparer.Ordinal);

    public bool IsAllowed(AgentTool tool)
    {
        ArgumentNullException.ThrowIfNull(tool);
        return tool.Access <= preferences.Level;
    }

    public async Task<AgentToolResult> InvokeAsync(AgentTool tool, JsonObject arguments, string client, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tool);

        if (!IsAllowed(tool))
        {
            Record(client, tool, AgentOperationOutcome.Refused, $"requires {tool.Access}, allowed {preferences.Level}");
            return AgentToolResult.Failure(
                refusal.For($"The tool '{tool.Name}'", tool.Access, preferences.Level));
        }

        var parsed = new AgentArguments(arguments);
        try
        {
            RefuseUnknownArguments(tool, arguments);
            if (await tool.ConfirmationAsync(parsed, ct).ConfigureAwait(true) is { } need)
                return await WithdrawableAsync(tool, parsed, need, arguments, client, ct).ConfigureAwait(true);
            return await RunAsync(tool, parsed, arguments, client, ct).ConfigureAwait(true);
        }
        catch (AgentArgumentException ex)
        {
            Record(client, tool, AgentOperationOutcome.Failed, ex.Message);
            return AgentToolResult.Failure(ex.Message);
        }
        catch (AgentHostException ex)
        {
            Record(client, tool, AgentOperationOutcome.Failed, ex.Message);
            return AgentToolResult.Failure(ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Agent tool {Tool} failed", tool.Name);
            Record(client, tool, AgentOperationOutcome.Failed, ex.GetType().Name);
            return AgentToolResult.Failure($"The tool '{tool.Name}' failed: {ex.Message}");
        }
    }

    private static void RefuseUnknownArguments(AgentTool tool, JsonObject arguments)
    {
        var schema = tool.InputSchema();
        if (schema["additionalProperties"] is not JsonValue closed || !closed.TryGetValue<bool>(out var allowed) || allowed) return;
        var known = schema["properties"] as JsonObject;
        var unknown = arguments.Select(pair => pair.Key).Where(name => known is null || !known.ContainsKey(name)).ToList();
        if (unknown.Count == 0) return;
        var expected = known is null || known.Count == 0 ? "none" : string.Join(", ", known.Select(pair => pair.Key));
        throw new AgentArgumentException(
            $"The tool '{tool.Name}' has no argument {string.Join(", ", unknown.Select(name => $"'{name}'"))}. Its arguments are: {expected}.");
    }

    private readonly Lock _queue = new();

    private Task _last = Task.CompletedTask;

    private async Task<AgentToolResult> WithdrawableAsync(AgentTool tool, AgentArguments parsed, AgentConfirmationNeed need, JsonObject arguments, string client, CancellationToken ct)
    {
        var key = $"{client}\n{tool.Name}\n{arguments.ToJsonString()}";
        using var withdraw = CancellationTokenSource.CreateLinkedTokenSource(ct);
        withdraw.CancelAfter((limits ?? new AgentLimits()).ConfirmationLifetime);
        lock (_queue)
        {
            if (_waiting.Remove(key, out var superseded)) superseded.Cancel();
            _waiting[key] = withdraw;
        }

        try
        {
            return await OneAtATimeAsync(() => ConfirmedAsync(tool, parsed, need, arguments, client, withdraw.Token, ct), withdraw.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && withdraw.IsCancellationRequested)
        {
            return Withdrawn(tool, need, arguments, client);
        }
        finally
        {
            lock (_queue)
                if (_waiting.TryGetValue(key, out var current) && ReferenceEquals(current, withdraw)) _waiting.Remove(key);
        }
    }

    private AgentToolResult Withdrawn(AgentTool tool, AgentConfirmationNeed need, JsonObject arguments, string client)
    {
        logger.LogInformation("Agent confirmation for {Tool} withdrawn: the call was repeated or not answered in time", tool.Name);
        Record(client, tool, AgentOperationOutcome.Declined, $"withdrawn {Summary(arguments)}");
        return AgentToolResult.Failure($"The confirmation was withdrawn because the call was repeated or not answered in time: {need.Summary}");
    }

    private async Task<AgentToolResult> OneAtATimeAsync(Func<Task<AgentToolResult>> run, CancellationToken ct)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (_queue)
        {
            previous = _last;
            _last = done.Task;
        }
        try
        {
            await previous.WaitAsync(ct).ConfigureAwait(true);
            return await run().ConfigureAwait(true);
        }
        finally
        {
            if (previous.IsCompleted) done.SetResult();
            else _ = previous.ContinueWith(_ => done.SetResult(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    private async Task<AgentToolResult> ConfirmedAsync(AgentTool tool, AgentArguments parsed, AgentConfirmationNeed need, JsonObject arguments, string client, CancellationToken ct, CancellationToken run)
    {
        if (!await confirmation.ConfirmAsync(new AgentConfirmationRequest(tool.Name, need.Kind, need.Subject, tool.Title), ct).ConfigureAwait(true))
        {
            ct.ThrowIfCancellationRequested();
            Record(client, tool, AgentOperationOutcome.Declined, $"{need.Kind.ToString().ToLowerInvariant()} {Summary(arguments)}");
            return AgentToolResult.Failure($"The user declined: {need.Summary}");
        }
        parsed.Confirm(need);
        return await RunAsync(tool, parsed, arguments, client, run).ConfigureAwait(true);
    }

    private async Task<AgentToolResult> RunAsync(AgentTool tool, AgentArguments parsed, JsonObject arguments, string client, CancellationToken ct)
    {
        var result = await tool.InvokeAsync(parsed, ct).ConfigureAwait(true);
        Record(client, tool, result.IsError ? AgentOperationOutcome.Failed : AgentOperationOutcome.Done, Summary(arguments));
        return result;
    }

    private void Record(string client, AgentTool tool, AgentOperationOutcome outcome, string? detail) =>
        log.Record(new AgentOperation(time.GetLocalNow(), client, tool.Name, outcome, detail, tool.Title));

    private string Summary(JsonObject arguments) =>
        string.Join(", ", arguments.Select(argument => $"{argument.Key}: {Shape(argument.Value)}"));

    private string Shape(JsonNode? value) => value switch
    {
        null => "null",
        JsonArray array => $"array({array.Count})",
        JsonObject members => $"object({members.Count})",
        JsonValue text when text.GetValueKind() == System.Text.Json.JsonValueKind.String => $"text({text.GetValue<string>().Length})",
        _ => value.GetValueKind().ToString().ToLowerInvariant(),
    };
}
