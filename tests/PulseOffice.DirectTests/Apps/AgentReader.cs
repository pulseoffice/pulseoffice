using System.Text.Json;
using System.Text.Json.Nodes;

namespace PulseOffice.DirectTests.Apps;

public sealed class AgentReader(IAgentConnection connection, CancellationToken ct)
{
    public async Task<string> TextAsync(string tool, JsonObject? arguments = null)
    {
        var reply = await connection.CallAsync(tool, arguments ?? [], ct).ConfigureAwait(false);
        if (reply.IsError) throw new AgentToolException(tool, reply.Text);
        return reply.Text.StartsWith('"') ? JsonSerializer.Deserialize<string>(reply.Text) ?? "" : reply.Text;
    }

    public async Task<JsonElement> JsonAsync(string tool, JsonObject? arguments = null)
    {
        var text = await TextAsync(tool, arguments).ConfigureAwait(false);
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    public async Task<int?> PageCountAsync(string module)
    {
        var reply = await connection.CallAsync("render_page", new JsonObject { ["module"] = module, ["page"] = 1 }, ct).ConfigureAwait(false);
        return reply.IsError ? null : reply.PageCount;
    }
}

public sealed class AgentToolException(string tool, string message) : Exception($"{tool}: {message}");
