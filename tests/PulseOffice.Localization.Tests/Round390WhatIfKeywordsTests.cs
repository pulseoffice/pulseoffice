using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round390WhatIfKeywordsTests
{
    [Theory]
    [InlineData(UiLanguage.English, "data table")]
    [InlineData(UiLanguage.Italian, "tabella dati")]
    [InlineData(UiLanguage.German, "Datentabelle")]
    [InlineData(UiLanguage.Spanish, "tabla de datos")]
    [InlineData(UiLanguage.French, "table de données")]
    public void The_data_table_tool_is_found_by_its_common_name(UiLanguage language, string word)
    {
        var catalog = new TextCatalog(language);

        Assert.Contains(word, catalog["command.ledger.data.multipleOperations.keywords"], StringComparison.Ordinal);
        Assert.True(catalog.Contains("command.ledger.analysis.scenarios.keywords"));
        Assert.True(catalog.Contains("command.ledger.analysis.solver.keywords"));
    }
}
