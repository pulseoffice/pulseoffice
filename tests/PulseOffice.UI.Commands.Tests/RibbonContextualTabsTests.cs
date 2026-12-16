using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public class RibbonContextualTabsTests
{
    private static readonly RibbonContextualTabs Tabs = new([("picture", SelectionKind.Image), ("pivot", SelectionKind.PivotTable)]);

    private static CommandDefinition Command(string id, string ribbonPath) => new()
    {
        Id = new CommandId(id),
        RibbonPath = ribbonPath,
        Module = ModuleKind.Sheets,
        Execute = (_, _) => Task.CompletedTask,
    };

    private static RibbonProjection Projection()
    {
        var registry = new CommandRegistry(new FakeTextCatalog());
        registry.RegisterRange([Command("home.bold", "home/font"), Command("image.crop", "picture/adjust"), Command("pivot.edit", "pivot/pivot")]);
        return new RibbonProjection(registry, RibbonDisplayMap.None, Tabs);
    }

    private static CommandContext Context(SelectionKind selection) => new(ModuleKind.Sheets, selection, DocumentState.None);

    [Fact]
    public void A_declared_tab_appears_only_with_its_selection()
    {
        var projection = Projection();

        Assert.Single(projection.Build(Context(SelectionKind.Cell)).Tabs);

        var model = projection.Build(Context(SelectionKind.Cell | SelectionKind.Image));
        Assert.Equal(2, model.Tabs.Count);
        Assert.True(model.Tabs[^1].IsContextual);
        Assert.NotNull(model.Tabs[^1].AccentHex);
    }

    [Fact]
    public void Each_declared_tab_follows_its_own_selection_kind()
    {
        var model = Projection().Build(Context(SelectionKind.Cell | SelectionKind.PivotTable));

        Assert.Equal(2, model.Tabs.Count);
        Assert.False(model.Tabs[0].IsContextual);
        Assert.True(model.Tabs[1].IsContextual);
    }

    [Fact]
    public void An_undeclared_tab_has_no_selection()
    {
        Assert.Null(Tabs.SelectionFor("home"));
        Assert.Equal(SelectionKind.Image, Tabs.SelectionFor("picture"));
    }
}
