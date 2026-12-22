using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round350SessionReopenTextTests
{
    [Theory]
    [InlineData(UiLanguage.English, "1 document was")]
    [InlineData(UiLanguage.Italian, "era aperto 1 documento.")]
    [InlineData(UiLanguage.German, "war 1 Dokument")]
    [InlineData(UiLanguage.Spanish, "1 documento abierto")]
    [InlineData(UiLanguage.French, "1 document était")]
    public void One_reopened_document_is_named_in_the_singular(UiLanguage language, string expected) =>
        Assert.Contains(expected, new TextCatalog(language).Format("session.reopen.explanation", 1), StringComparison.Ordinal);
}
