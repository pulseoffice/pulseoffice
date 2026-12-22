using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Sheets.UI.Scripting;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round358ScriptErrorTextTests
{
    [Fact]
    public void A_bad_reference_is_reported_in_the_interface_language_without_dotnet_text()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var failure = Assert.ThrowsAny<ArgumentException>(() => new ScriptReferences().Address("ZZZ9"));

        var shown = ScriptMessages.Failure(failure.Message, new ScriptPosition(1, 1), "E", failure).Describe(key => texts[key]);

        Assert.Contains("'ZZZ9' non è un riferimento di cella", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("Parameter", shown, StringComparison.Ordinal);
    }

    [Fact]
    public void Range_gives_the_shown_text_like_Read()
    {
        using var shown = new LedgerFacadeContractTests.Fixture();
        shown.Sheet.Write("A1", 3.3);

        Assert.Equal(shown.Sheet.Read("A1"), shown.Sheet.Range("A1:A1")[0][0]);
    }
}
