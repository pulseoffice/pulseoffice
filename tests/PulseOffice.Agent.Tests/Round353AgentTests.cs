using System.Text.Json.Nodes;
using PulseOffice.Agent.Hosting;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round353AgentTests
{
    [Fact]
    public async Task Export_reports_what_the_format_cannot_hold()
    {
        var harness = new Harness();
        var document = harness.Workspace.Add(ModuleKind.Sheets, "Book");
        harness.Workspace.ExportLosses = [new AgentExportLoss("CSV001", "CSV holds a single sheet: only 'Second' is saved.")];

        var result = await harness.CallAsync("export_document", new JsonObject { ["document"] = document.Id, ["path"] = "/tmp/round353.csv" });

        var text = Assert.IsType<PulseOffice.Agent.Tools.AgentText>(Assert.Single(result.Content)).Text;
        Assert.False(result.IsError);
        Assert.Contains("CSV001", text, StringComparison.Ordinal);
        Assert.Contains("losses", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Commands_are_confirmed_and_labelled_in_the_interface_language()
    {
        var harness = new Harness();
        harness.Workspace.Add(ModuleKind.Sheets, "Book");
        var index = harness.Commands.Commands.FindIndex(command => command.Id == "ledger.sheet.delete");
        harness.Commands.Commands[index] = harness.Commands.Commands[index] with { InterfaceTitle = "Elimina foglio" };

        await harness.CallAsync("run_command", new JsonObject { ["id"] = "ledger.sheet.delete" });

        Assert.Contains("Elimina foglio", Assert.Single(harness.Confirmation.Asked).Subject, StringComparison.Ordinal);
        Assert.Equal("Elimina foglio", Assert.Single(harness.Commands.UndoLabels));
    }
}

public sealed class Round353ScriptResultTests
{
    [Fact]
    public async Task Writes_answer_true_and_argument_errors_skip_the_engine_text()
    {
        var harness = new Harness();
        harness.Workspace.Add(ModuleKind.Sheets, "Book");

        var written = await harness.CallAsync("ledger_sheet_Write", new JsonObject { ["reference"] = "A1", ["value"] = "abc" });
        var wrong = await harness.CallAsync("ledger_sheet_Write", new JsonObject { ["reference"] = new JsonArray(1, 2), ["value"] = new JsonObject { ["x"] = 1 } });

        Assert.Equal("true", Assert.IsType<PulseOffice.Agent.Tools.AgentText>(Assert.Single(written.Content)).Text);
        Assert.DoesNotContain("No public methods", Assert.IsType<PulseOffice.Agent.Tools.AgentText>(Assert.Single(wrong.Content)).Text, StringComparison.Ordinal);
    }
}
