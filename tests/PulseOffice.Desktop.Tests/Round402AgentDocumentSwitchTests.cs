using PulseOffice.Testing;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Agent;
using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.Security;
using PulseOffice.Agent.Tools;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round402AgentDocumentSwitchTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round402-agent-" + Guid.NewGuid().ToString("N"));

    public Round402AgentDocumentSwitchTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        PulseOffice.Testing.TestDataHome.Restore();
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class EditAccess : IAgentPreferences
    {
        public bool Enabled => true;

        public int Port => 0;

        public AgentAccessLevel Level => AgentAccessLevel.Edit;

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }

    private sealed class Agent(ServiceProvider provider)
    {
        private readonly IAgentToolCatalog _catalog = provider.GetRequiredService<AgentModule>().Services.GetRequiredService<IAgentToolCatalog>();
        private readonly IAgentToolInvoker _invoker = provider.GetRequiredService<AgentModule>().Services.GetRequiredService<IAgentToolInvoker>();

        public async Task<(bool Error, string Text)> Call(string tool, JsonObject arguments)
        {
            var running = _invoker.InvokeAsync(_catalog.Find(tool)!, arguments, "round402", CancellationToken.None);
            while (!running.IsCompleted) Dispatcher.UIThread.RunJobs();
            var result = await running;
            Dispatcher.UIThread.RunJobs();
            return (result.IsError, string.Join("\n", result.Content.OfType<AgentText>().Select(text => text.Text)));
        }

        public async Task<JsonNode?> Works(string tool, JsonObject arguments)
        {
            var (error, text) = await Call(tool, arguments);
            Assert.False(error, $"{tool} failed: {text}");
            return JsonNode.Parse(text.Split('\n')[^1]);
        }
    }

    private Task Run(Func<Agent, Task> body) => _session.Dispatch(async () =>
    {
        var services = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable());
        services.AddSingleton<IAgentPreferences>(new EditAccess());
        await using var provider = services.BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            await body(new Agent(provider));
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public Task A_ledger_write_after_another_document_became_active_reaches_the_workbook() => Run(async agent =>
    {
        await agent.Works("create_document", new JsonObject { ["module"] = "ledger" });
        await agent.Works("ledger_sheet_Write", new JsonObject { ["reference"] = "A1", ["value"] = 1 });
        await agent.Works("create_document", new JsonObject { ["module"] = "deck" });

        await agent.Works("ledger_sheet_Write", new JsonObject { ["reference"] = "C1", ["value"] = 3 });

        Assert.Equal("3", (await agent.Works("ledger_sheet_Read", new JsonObject { ["reference"] = "C1" }))!.GetValue<string>());
    });

    [Fact]
    public Task An_unknown_argument_is_refused_with_the_expected_ones() => Run(async agent =>
    {
        await agent.Works("create_document", new JsonObject { ["module"] = "ledger" });

        var (error, text) = await agent.Call("ledger_sheet_Write", new JsonObject { ["reference"] = "A1", ["value"] = 1, ["extra"] = 2 });

        Assert.True(error);
        Assert.Contains("'extra'", text, StringComparison.Ordinal);
        Assert.Contains("reference", text, StringComparison.Ordinal);
    });

    [Fact]
    public Task An_unsaved_ledger_document_has_an_empty_name_like_folio_and_deck() => Run(async agent =>
    {
        await agent.Works("create_document", new JsonObject { ["module"] = "ledger" });
        await agent.Works("create_document", new JsonObject { ["module"] = "folio" });

        var properties = (await agent.Works("ledger_doc_properties", []))!;
        var name = properties is JsonValue text ? JsonNode.Parse(text.GetValue<string>())!["Name"] : properties["Name"];

        Assert.Equal(string.Empty, name!.GetValue<string>());
    });

    [Fact]
    public Task A_folio_paragraph_out_of_range_names_one_paragraph_in_the_singular() => Run(async agent =>
    {
        await agent.Works("create_document", new JsonObject { ["module"] = "folio" });

        var (error, text) = await agent.Call("folio_doc_Paragraph", new JsonObject { ["paragraph"] = 5 });

        Assert.True(error);
        Assert.Contains("has 1 paragraph,", text, StringComparison.Ordinal);
    });
}
