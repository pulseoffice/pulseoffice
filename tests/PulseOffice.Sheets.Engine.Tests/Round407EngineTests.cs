using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public class Round407EngineTests
{
    private static readonly ServiceProvider Provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();

    private static (Workbook Book, CalculationEngine Engine) Fresh()
    {
        var workbook = Workbook.CreateDefault();
        return (workbook, Provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook));
    }

    private static SheetCell At(int row, int column) => new(0, new CellAddress(row, column));

    [Fact]
    public void Precision_as_shown_rounds_referenced_values_to_their_format()
    {
        var (book, engine) = Fresh();
        var style = book.Styles.Intern(book.Styles.Get(StyleCatalog.DefaultStyleId) with { NumberFormatId = book.NumberFormats.Register("0.00") });
        engine.SetFormula(At(0, 0), "=1/3");
        book.Sheets[0].SetStyle(new CellAddress(0, 0), style);
        engine.SetFormula(At(1, 0), "=A1*3");
        Assert.Equal(1, engine.GetValue(At(1, 0)).AsNumber(), 9);

        book.Calculation = book.Calculation with { PrecisionAsShown = true };
        engine.RecalculateAll();
        Assert.Equal(0.99, engine.GetValue(At(1, 0)).AsNumber(), 9);
    }

    [Fact]
    public void Manual_mode_of_the_workbook_defers_recalculation()
    {
        var (book, engine) = Fresh();
        engine.SetValue(At(0, 0), CellValue.Number(1));
        engine.SetFormula(At(0, 1), "=A1+1");
        book.Calculation = book.Calculation with { ManualCalculation = true };
        engine.SetValue(At(0, 0), CellValue.Number(5));
        Assert.False(engine.CalculatesAutomatically);
        Assert.Equal(2, engine.GetValue(At(0, 1)).AsNumber());
        engine.RecalculateAll();
        Assert.Equal(6, engine.GetValue(At(0, 1)).AsNumber());
    }

    [Theory]
    [InlineData("=B1:B4", "=@B1:B4")]
    [InlineData("=SUM(IF(B1:B4>2;1;0))", "=SUM(IF(@B1:B4>2;1;0))")]
    [InlineData("=SUM(B1:B4)", "=SUM(B1:B4)")]
    public void Implicit_intersection_is_made_explicit_where_operators_intersect(string formula, string expected) =>
        Assert.Equal(expected, new ImplicitIntersectionText().Explicit(formula).Replace(" ", string.Empty, StringComparison.Ordinal));

    [Fact]
    public void Totals_row_off_and_on_keeps_the_chosen_functions_and_labels()
    {
        var (book, engine) = Fresh();
        var sheet = book.Sheets[0];
        sheet[CellAddress.First] = new Cell { Value = CellValue.Text("Mese") };
        sheet[new CellAddress(0, 1)] = new Cell { Value = CellValue.Text("Costi") };
        sheet[new CellAddress(1, 1)] = new Cell { Value = CellValue.Number(2) };
        sheet[new CellAddress(2, 1)] = new Cell { Value = CellValue.Number(4) };
        engine.RecalculateAll();
        var totals = new TableTotals(new TableTotalFunctions());
        var table = new DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(2, 1)) };
        book.DatabaseRanges.Define(table);
        table = totals.Add(engine, table, "Totale")!;
        engine.SetFormula(At(3, 1), "=SUBTOTAL(101;B2:B3)");
        engine.SetValue(At(3, 0), CellValue.Text("Media"));

        table = totals.Add(engine, totals.Remove(engine, table), "Totale")!;

        Assert.Equal("Media", sheet.GetValue(new CellAddress(3, 0)).AsText());
        Assert.Equal(3, engine.GetValue(At(3, 1)).AsNumber());
        Assert.Contains("101", sheet[new CellAddress(3, 1)].Formula, StringComparison.Ordinal);
    }

    [Fact]
    public void Array_parts_and_unloaded_external_books_are_recognised()
    {
        var (book, _) = Fresh();
        book.Sheets[0].SetArrayFormula(new CellRange(new CellAddress(1, 6), new CellAddress(2, 6)), "=SEQUENCE(2)");
        var parts = new ArrayFormulaParts();
        Assert.True(parts.Splits(book.Sheets[0], CellRange.Single(new CellAddress(2, 6))));
        Assert.False(parts.Splits(book.Sheets[0], new CellRange(new CellAddress(0, 6), new CellAddress(3, 6))));
        Assert.True(new ExternalBookLinks().AwaitsSource(book, "='[/x/tb.xlsx]Foglio1'!B3"));
    }
}
