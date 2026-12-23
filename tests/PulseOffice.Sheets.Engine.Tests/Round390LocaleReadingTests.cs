using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round390LocaleReadingTests
{
    [Fact]
    public void Value_reads_the_dates_that_datevalue_and_cell_input_read()
    {
        var italian = Engine("it-IT");
        Assert.Equal(46086, Evaluate(italian, "=VALUE(\"5/3/2026\")").AsNumber());
        Assert.Equal(46086, Evaluate(italian, "=VALUE(\"5 marzo 2026\")").AsNumber());
        Assert.Equal("#VALUE!", Evaluate(italian, "=VALUE(\"1,234.5\")").ToString());
        Assert.Equal(46086, Evaluate(Engine("de-DE"), "=VALUE(\"5.3.2026\")").AsNumber());
    }

    [Fact]
    public void A_locale_tag_in_a_format_names_months_and_days_in_its_language()
    {
        var italian = Engine("it-IT");
        Assert.Equal("March", Evaluate(italian, "=TEXT(45000,\"[$-409]mmmm\")").ToString());
        Assert.Equal("marzo", Evaluate(italian, "=TEXT(45000,\"mmmm\")").ToString());
        Assert.Equal("März", Evaluate(italian, "=TEXT(45000,\"[$-407]mmmm\")").ToString());
    }

    private static CalculationEngine Engine(string culture)
    {
        var provider = new ServiceCollection()
            .AddSingleton<ISpreadsheetLocale>(new FixedSpreadsheetLocale(new CultureInfo(culture)))
            .AddSheetsEngine()
            .BuildServiceProvider();
        return provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook.CreateDefault());
    }

    private static CellValue Evaluate(CalculationEngine engine, string formula)
    {
        var cell = new SheetCell(0, new CellAddress(0, 0));
        engine.SetFormula(cell, formula);
        return engine.GetValue(cell);
    }
}
