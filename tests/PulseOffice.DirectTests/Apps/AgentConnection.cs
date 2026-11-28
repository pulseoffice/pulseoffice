using System.Net.Sockets;
using System.Text.Json.Nodes;
using PulseOffice.Tools.McpClient;

namespace PulseOffice.DirectTests.Apps;

public sealed record AgentReply(string Text, bool IsError, int? PageCount);

public interface IAgentConnection : IAsyncDisposable
{
    Task<AgentReply> CallAsync(string tool, JsonObject arguments, CancellationToken ct);
}

public interface IAgentConnector
{
    Task<IAgentConnection?> ConnectAsync(Uri address, string codeFile, TimeSpan patience, CancellationToken ct);
}

public sealed class McpAgentConnector : IAgentConnector
{
    public async Task<IAgentConnection?> ConnectAsync(Uri address, string codeFile, TimeSpan patience, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + patience;
        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(codeFile))
            {
                var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                var client = new McpHttpClient(http, address, (await File.ReadAllTextAsync(codeFile, ct).ConfigureAwait(false)).Trim());
                try
                {
                    await client.InitializeAsync(ct).ConfigureAwait(false);
                    return new McpAgentConnection(client, http);
                }
                catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or SocketException or TaskCanceledException)
                {
                    http.Dispose();
                }
            }
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        return null;
    }
}

public sealed class McpAgentConnection(McpHttpClient client, HttpClient http) : IAgentConnection
{
    public async Task<AgentReply> CallAsync(string tool, JsonObject arguments, CancellationToken ct)
    {
        var result = await client.RequestAsync("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments }, ct).ConfigureAwait(false);
        var texts = new List<string>();
        int? pages = null;
        foreach (var item in result["content"]?.AsArray() ?? [])
        {
            if (item?["type"]?.GetValue<string>() != "text") continue;
            var text = item["text"]!.GetValue<string>();
            if (text.StartsWith("{\"page\"", StringComparison.Ordinal) && JsonNode.Parse(text)?["pageCount"] is { } count)
                pages = count.GetValue<int>();
            else
                texts.Add(text);
        }
        return new AgentReply(string.Join("\n", texts), result["isError"]?.GetValue<bool>() == true, pages);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await client.EndAsync(limit.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
        }
        http.Dispose();
    }
}
