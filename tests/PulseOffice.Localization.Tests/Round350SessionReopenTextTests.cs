using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round350SessionReopenTextTests
{
    [Theory]
    [InlineData("en", "1 document was")]
    [InlineData("it", "era aperto 1 documento.")]
    [InlineData("de", "war 1 Dokument")]
    [InlineData("es", "1 documento abierto")]
    [InlineData("fr", "1 document était")]
    public void One_reopened_document_is_named_in_the_singular(UiLanguage language, string expected) =>
        Assert.Contains(expected, new TextCatalog(language).Format("session.reopen.explanation", 1), StringComparison.Ordinal);
}
