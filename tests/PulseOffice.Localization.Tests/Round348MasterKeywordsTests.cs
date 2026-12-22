using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round348MasterKeywordsTests
{
    [Fact]
    public void The_master_view_is_found_by_the_italian_word_schema()
    {
        Assert.Contains("schema", new TextCatalog(UiLanguage.Italian)["command.deck.view.master.keywords"], StringComparison.Ordinal);
    }
}
