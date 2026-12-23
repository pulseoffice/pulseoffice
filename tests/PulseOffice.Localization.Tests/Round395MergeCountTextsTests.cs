using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round395MergeCountTextsTests
{
    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void The_merge_message_counts_letters_and_records(UiLanguage language)
    {
        var text = new TextCatalog(language).Format("folio.mailMerge.done", 2, 4);

        Assert.Contains("2", text, StringComparison.Ordinal);
        Assert.Contains("4", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void The_envelope_hint_names_a_column_without_a_merge_source(UiLanguage language)
    {
        var catalog = new TextCatalog(language);

        Assert.NotEqual("folio.envelope.column", catalog["folio.envelope.column"]);
        Assert.Contains(catalog["folio.envelope.column"], catalog.Format("folio.envelope.mergeFields", "«" + catalog["folio.envelope.column"] + "»"), StringComparison.Ordinal);
    }
}
