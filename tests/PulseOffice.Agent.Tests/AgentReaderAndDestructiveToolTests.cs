using System.Text.Json.Nodes;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class AgentReaderAndDestructiveToolTests
{
    [Fact]
    public async Task A_json_reader_is_a_read_tool_and_returns_parsed_json()
    {
        var harness = new Harness();
        harness.Workspace.Add(PulseOffice.Foundation.Modules.ModuleKind.Sheets, "Conti");
        var tool = harness.Catalog.Find("ledger_sheet_Inspect")!;
        Assert.Equal(AgentAccessLevel.Read, tool.Access);
        Assert.True(tool.Annotations.ReadOnly);

        await harness.CallAsync("ledger_sheet_Write", new JsonObject { ["reference"] = "A1", ["value"] = "abc" });
        var result = await harness.CallAsync("ledger_sheet_Inspect", new JsonObject { ["reference"] = "A1" });

        Assert.False(result.IsError);
        var node = JsonNode.Parse(((AgentText)result.Content[0]).Text)!;
        Assert.Equal("A1", node["Reference"]!.GetValue<string>());
        Assert.Equal(3, node["Value"]!.GetValue<int>());
        Assert.Equal(["Write title"], harness.Workspace.UndoSteps);
    }

    [Fact]
    public async Task A_destructive_member_is_an_edit_tool_marked_destructive_confirmed_first_and_undoable()
    {
        var harness = new Harness();
        harness.Workspace.Add(PulseOffice.Foundation.Modules.ModuleKind.Sheets, "Conti");
        var tool = harness.Catalog.Find("ledger_sheet_Erase")!;
        Assert.Equal(AgentAccessLevel.Edit, tool.Access);
        Assert.True(tool.Annotations.Destructive);
        Assert.False(tool.Annotations.ReadOnly);
        Assert.Contains("confirms it first", tool.Description, StringComparison.Ordinal);
        Assert.Contains("undoable", tool.Description, StringComparison.Ordinal);
        Assert.False(harness.Catalog.Find("ledger_sheet_Write")!.Annotations.Destructive);

        await harness.CallAsync("ledger_sheet_Write", new JsonObject { ["reference"] = "A1", ["value"] = 1 });
        var erased = await harness.CallAsync("ledger_sheet_Erase", new JsonObject { ["reference"] = "A1" });

        Assert.False(erased.IsError);
        Assert.Equal("true", ((AgentText)erased.Content[0]).Text);
        Assert.Equal(string.Empty, harness.Sheet.Read("A1"));
        Assert.Equal(["Write title", "Erase title"], harness.Workspace.UndoSteps);
        Assert.Equal(AgentConfirmationKind.Destructive, Assert.Single(harness.Confirmation.Asked).Kind);
    }

    [Fact]
    public async Task A_member_that_reads_a_file_asks_to_read_and_one_that_writes_asks_to_write()
    {
        var harness = new Harness();
        var reader = harness.Catalog.Find("ledger_sheet_ImportPicture")!;
        var writer = harness.Catalog.Find("ledger_sheet_ExportPdf")!;
        var arguments = new AgentArguments(new JsonObject { ["path"] = "/tmp/x" });
        harness.Files.Existing.Add("/tmp/x");

        Assert.Equal(AgentAccessLevel.Files, reader.Access);
        Assert.False(reader.Annotations.Destructive);
        Assert.True(writer.Annotations.Destructive);
        Assert.Equal(AgentConfirmationKind.FileRead, (await reader.ConfirmationAsync(arguments, CancellationToken.None))!.Kind);
        Assert.Equal(AgentConfirmationKind.FileAccess, (await writer.ConfirmationAsync(arguments, CancellationToken.None))!.Kind);
    }
}
