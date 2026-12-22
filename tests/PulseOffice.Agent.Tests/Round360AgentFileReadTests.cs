using System.Text.Json.Nodes;
using PulseOffice.Agent.Tools;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round360AgentFileReadTests
{
    [Fact]
    public async Task A_missing_file_is_not_asked_about_before_the_call_fails()
    {
        var reader = new Harness().Catalog.Find("ledger_sheet_ImportPicture")!;

        Assert.Null(await reader.ConfirmationAsync(new AgentArguments(new JsonObject { ["path"] = "/tmp/missing-video.mp4" }), CancellationToken.None));
    }
}
