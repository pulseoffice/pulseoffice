using PulseOffice.Localization;
using PulseOffice.UI.Controls.History;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class HistoryStepNamesTests
{
    private readonly HistoryStepNames _names = new(new TextCatalog(UiLanguage.Italian));

    [Theory]
    [InlineData("Modifica il grafico…", "Modifica il grafico")]
    [InlineData("Edit chart...", "Edit chart")]
    [InlineData("Inserisci riga", "Inserisci riga")]
    public void Step_names_drop_the_menu_ellipsis(string description, string phrase) =>
        Assert.Equal(phrase, _names.Phrase(description));
}
