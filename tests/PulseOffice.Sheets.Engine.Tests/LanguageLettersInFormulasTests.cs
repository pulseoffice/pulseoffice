using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class LanguageLettersInFormulasTests
{
    private static readonly FunctionNameVocabulary Vocabulary = new();
    private readonly FormulaLocalization _formulas = new(new FormulaParser(), Vocabulary);

    [Theory]
    [InlineData("tr", "=bilgi(\"x\")", "=INFO(\"x\")")]
    [InlineData("tr", "=BILGI(\"x\")", "=INFO(\"x\")")]
    [InlineData("tr", "=satır(A1)", "=ROW(A1)")]
    [InlineData("tr", "=kırp(A1)", "=TRIM(A1)")]
    [InlineData("tr", "=if(A1;1;2)", "=IF(A1;1;2)")]
    [InlineData("tr", "=index(A1:B2;1;1)", "=INDEX(A1:B2;1;1)")]
    [InlineData("tr", "=yanlış", "=FALSE")]
    [InlineData("tr", "=#sayı!", "=#NUM!")]
    [InlineData("tr", "=işlem_adım+1", "=işlem_adım+1")]
    [InlineData("it", "=se(A1;1;2)", "=IF(A1;1;2)")]
    [InlineData("it", "=if(A1;1;2)", "=IF(A1;1;2)")]
    [InlineData("de", "=zählenwenn(A1:A2;1)", "=COUNTIF(A1:A2;1)")]
    [InlineData("en", "=index(A1:B2,1,1)", "=INDEX(A1:B2;1;1)")]
    public void Names_typed_in_lower_case_are_recognised(string language, string typed, string canonical) =>
        Assert.Equal(canonical, _formulas.ToCanonical(typed, language));

    [Theory]
    [InlineData("tr")]
    [InlineData("de")]
    [InlineData("pl")]
    public void Every_local_and_english_name_is_read_in_lower_case(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        var functions = new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<IFunctionRegistry>();
        foreach (var function in functions.All)
        {
            var local = Vocabulary.ToLanguage(function.Name, language);
            var expected = Vocabulary.ToCanonical(local, language);
            if (local != function.Name) Assert.Equal(expected, Vocabulary.ToCanonical(local.ToLower(culture), language), ignoreCase: true);
            Assert.Equal(Vocabulary.ToCanonical(function.Name, language), Vocabulary.ToCanonical(function.Name.ToLowerInvariant(), language), ignoreCase: true);
        }
        Assert.Equal("INDEX", Vocabulary.ToCanonical("index", language), ignoreCase: true);
    }

    [Fact]
    public void Completion_finds_names_with_the_other_i()
    {
        var completion = new FormulaCompletion();
        string[] names = ["BİLGİ", "SATIR", "SUM"];

        Assert.Equal(["BİLGİ"], completion.Matches("=bil", 4, names, new WordMatching().For("tr")));
        Assert.Equal(["SATIR"], completion.Matches("=satı", 5, names, new WordMatching().For("tr")));
        Assert.Empty(completion.Matches("=satı", 5, names));
    }

    [Theory]
    [InlineData("tr-TR", "%50", 0.5)]
    [InlineData("tr-TR", "50%", 0.5)]
    [InlineData("tr-TR", "%1.234,5", 12.345)]
    [InlineData("it-IT", "50%", 0.5)]
    [InlineData("it-IT", "%50", null)]
    public void Texts_are_read_as_percentages(string culture, string text, double? expected)
    {
        var read = new NumericText(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture))).TryReadGrouped(text, out var number);

        Assert.Equal(expected, read ? number : null);
    }

    [Theory]
    [InlineData("tr-TR", "Genel;-Genel", "General;-General")]
    [InlineData("tr-TR", "gg.aa.yyyy", "dd.mm.yyyy")]
    [InlineData("de-DE", "Standard;-Standard", "General;-General")]
    [InlineData("sk-SK", "Všeobecné", "General")]
    [InlineData("en-US", "General;0", "General;0")]
    public void The_text_function_reads_the_general_word(string culture, string format, string expected)
    {
        var locale = new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(culture));

        Assert.Equal(expected, new LocalizedFormatTokens(locale, new LocalFormatSeparators(locale)).ToCanonical(format));
    }

    [Fact]
    public void A_sheet_is_found_in_any_case_under_a_turkish_interface()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var workbook = Workbook.CreateDefault();
            workbook.AddSheet("INDEX");

            Assert.Equal(1, new SheetRangeReferences().Parse(workbook, "index!A1", 0)?.SheetIndex);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
