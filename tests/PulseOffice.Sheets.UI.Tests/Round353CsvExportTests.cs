using System.Globalization;
using System.Text;
using PulseOffice.Formats.Interchange;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Dialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round353CsvExportTests
{
    [Fact]
    public void Defaults_follow_the_spreadsheet_locale_and_tab_separated_text()
    {
        var italian = new CsvExportDefaults(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")));
        var english = new CsvExportDefaults(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("en-US")));

        Assert.Equal(';', italian.For(CsvFormats.Csv).Delimiter.Separator);
        Assert.Equal("it-IT", italian.For(CsvFormats.Csv).Culture.Name);
        Assert.Equal(',', english.For(CsvFormats.Csv).Delimiter.Separator);
        Assert.Equal('\t', italian.For(CsvFormats.Text).Delimiter.Separator);
    }

    [Fact]
    public void The_export_prompt_reads_every_choice()
    {
        var texts = new TextCatalog(UiLanguage.English);
        var choices = new CsvImportPrompt(null!, texts, null!, null!);
        var prompt = new CsvExportPrompt(null!, texts, choices, new CodePages());
        var encodings = choices.EncodingChoices(Encoding.UTF8);
        var languages = choices.LanguageChoices(CultureInfo.GetCultureInfo("de-DE"));
        var answers = new Dictionary<string, object>
        {
            ["separator"] = 2,
            ["quoting"] = 1,
            ["guard"] = true,
            ["encoding"] = encodings.ToList().FindIndex(choice => choice.CodePage == 1252),
            ["language"] = languages.ToList().FindIndex(choice => choice.Culture == "de-DE"),
        };

        var chosen = prompt.Chosen(CsvOptions.Default, answers, encodings, languages);

        Assert.Equal('\t', chosen.Delimiter.Separator);
        Assert.True(chosen.Delimiter.AlwaysQuote);
        Assert.True(chosen.GuardFormulas);
        Assert.Equal(1252, chosen.Encoding.CodePage);
        Assert.Equal("de-DE", chosen.Culture.Name);
    }
}
