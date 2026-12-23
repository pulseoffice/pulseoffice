using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round381SpanishWidthTests
{
    [Theory]
    [InlineData("setting.deck.view.slidePaneWidth.title")]
    [InlineData("setting.deck.view.sorterSlideWidth.title")]
    [InlineData("command.ledger.format.optimalColumnWidth.title")]
    [InlineData("api.cells.Columns.summary")]
    public void Spanish_width_strings_say_ancho(string key)
    {
        var text = new TextCatalog(UiLanguage.Spanish)[key];

        Assert.StartsWith("Ancho", text, StringComparison.Ordinal);
    }
}
