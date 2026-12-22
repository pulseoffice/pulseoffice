using PulseOffice.Agent.Hosting;
using PulseOffice.Agent.UI;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round353AgentToolTitlesTests
{
    private sealed class OneRoot : IAgentScriptCatalog
    {
        public ScriptApiCatalog Catalog { get; } = Build();

        private static ScriptApiCatalog Build()
        {
            var catalog = new ScriptApiCatalog();
            catalog.Register(new ApiSymbol
            {
                Name = "sheet",
                QualifiedName = "sheet",
                Kind = ApiSymbolKind.Class,
                TypeName = "Sheet",
                Module = ModuleKind.Sheets,
                Members = [new ApiSymbol { Name = "Read", QualifiedName = "sheet.Read", Kind = ApiSymbolKind.Method, Module = ModuleKind.Sheets }],
            });
            return catalog;
        }
    }

    [Fact]
    public void Recent_operations_name_generated_tools_in_the_interface_language()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var titles = new AgentToolTitles(texts, new OneRoot(), new AgentModuleNames());

        Assert.Equal(texts["api.sheet.Read.title"], titles.Of("ledger_sheet_Read", "Read cell"));
        Assert.NotEqual("Read cell", titles.Of("ledger_sheet_Read", "Read cell"));
    }
}
