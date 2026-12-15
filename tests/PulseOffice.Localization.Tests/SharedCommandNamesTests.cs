using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class SharedCommandNamesTests
{
    [Theory]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void The_same_concept_has_one_name_in_every_module(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        Assert.Equal(texts["command.folio.object.openPackaged.title"], texts["command.ledger.object.openPackaged.title"]);
        Assert.Equal(texts["command.folio.object.openPackaged.title"], texts["command.deck.object.openPackaged.title"]);
        Assert.Equal(texts["command.folio.insert.object.title"], texts["command.ledger.insert.objectFile.title"]);
        Assert.Equal(texts["command.folio.insert.object.title"], texts["command.deck.insert.object.title"]);
        Assert.Equal(texts["command.folio.insert.symbol.title"], texts["command.ledger.insert.symbol.title"]);
        Assert.Equal(texts["command.folio.insert.symbol.title"], texts["command.deck.insert.symbol.title"]);
        Assert.Equal(texts["command.ledger.view.gallery.title"], texts["dialog.assetPicker.title"]);
    }
}
