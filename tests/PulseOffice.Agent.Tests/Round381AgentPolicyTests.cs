using System.Text.Json.Nodes;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Tools;
using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.Agent.Tests;

public sealed class Round381AgentPolicyTests
{
    private readonly AgentCommandPolicy _policy = new();

    [Theory]
    [InlineData("shell.file.printPreview")]
    [InlineData("shell.file.printerSetup")]
    public void A_file_command_that_only_opens_a_surface_is_not_confirmed_as_irreversible(string id)
    {
        var command = new AgentCommandInfo(id, id, null, "File", "file", ModuleKind.Shell, true);

        Assert.False(_policy.IsIrreversible(command));
        Assert.Null(_policy.ConfirmationOf(command));
    }

    [Fact]
    public void A_declared_irreversible_command_is_confirmed()
    {
        var print = new AgentCommandInfo("shell.file.print", "Print", null, "File", "file", ModuleKind.Shell, true, Irreversible: true);

        Assert.Equal(AgentConfirmationKind.Irreversible, _policy.ConfirmationOf(print));
    }

    [Fact]
    public async Task A_command_refused_by_the_level_names_the_settings_page()
    {
        var harness = new Harness { Preferences = { Level = AgentAccessLevel.Edit } };

        var refused = await harness.CallAsync("run_command", new JsonObject { ["id"] = "shell.file.exportPdf" });

        var text = Assert.IsType<AgentText>(Assert.Single(refused.Content)).Text;
        Assert.Contains("Settings > AI agent", text, StringComparison.Ordinal);
        Assert.Contains("'Read and edit'", text, StringComparison.Ordinal);
    }
}
