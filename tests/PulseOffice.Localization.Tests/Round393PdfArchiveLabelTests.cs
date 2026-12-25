using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round393PdfArchiveLabelTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Archive_label_names_no_conformance_level_and_the_note_names_both(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        Assert.DoesNotContain("2b", texts["pdf.export.archive"], StringComparison.Ordinal);
        Assert.Contains("PDF/A-2a", texts["pdf.export.archive.note"], StringComparison.Ordinal);
        Assert.Contains("PDF/A-2b", texts["pdf.export.archive.note"], StringComparison.Ordinal);
    }
}
