using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round355HyperlinkNameTests
{
    [Fact]
    public void The_hyperlink_command_has_one_italian_name_and_is_found_as_ipertestuale()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        Assert.Equal(texts["command.ledger.insert.hyperlink.title"], texts["command.folio.insert.hyperlink.title"]);
        Assert.Equal(texts["command.deck.insert.hyperlink.title"], texts["command.folio.insert.hyperlink.title"]);
        Assert.Contains("ipertestuale", texts["command.folio.insert.hyperlink.keywords"], StringComparison.Ordinal);
    }
}
