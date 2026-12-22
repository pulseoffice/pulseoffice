using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round361LabelTextsTests
{
    [Theory]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Status_totals_use_the_menu_names_and_the_printer_field_does_not_repeat_its_section(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        foreach (var aggregate in new[] { "minimum", "maximum", "sum", "average" })
            Assert.StartsWith(texts[$"status.aggregate.{aggregate}"], texts[$"status.aggregate.{aggregate}.value"]);
        Assert.NotEqual(texts["print.section.printer"], texts["print.printer.name"]);
        Assert.Equal(texts["command.folio.format.fontSize.title"], texts["command.ledger.font.size.title"]);
        Assert.Equal(texts["command.folio.format.fontSize.title"], texts["command.deck.format.fontSize.title"]);
    }
}
