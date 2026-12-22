using PulseOffice.Foundation.Modules;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round353BreadcrumbTests
{
    [Fact]
    public void A_group_named_like_its_submenu_appears_once_in_the_trail()
    {
        var texts = new FakeTextCatalog();
        texts.Add("menu.tools", "Strumenti");
        texts.Add("menu.tools.language", "Lingua");
        texts.Add("menu.tools.language.language", "Lingua");
        var command = new CommandDefinition
        {
            Id = new CommandId("folio.language.selection"),
            Module = ModuleKind.Documents,
            MenuPath = "tools/language/language",
            Execute = (_, _) => Task.CompletedTask,
        };

        Assert.Equal("Strumenti › Lingua", new CommandRegistry(texts).MenuTrailOf(command));
    }
}
