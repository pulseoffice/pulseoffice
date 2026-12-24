using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round415FormulaEntryTests
{
    private static readonly IServiceProvider Services = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();

    private static readonly FormulaLocalization Localization = new(new FormulaParser(), new FunctionNameVocabulary());

    private static (Workbook Book, CalculationEngine Engine) Fresh()
    {
        var book = Workbook.CreateDefault();
        return (book, Services.GetRequiredService<ICalculationEngineFactory>().Create(book));
    }

    private static SheetCell At(string address) => new(0, A(address));

    private static CellAddress A(string text) => CellAddress.TryParseA1(text, out var address) ? address : throw new ArgumentException(text);

    [Theory]
    [InlineData("=SOMMA(1;2", "=SUM(1;2)")]
    [InlineData("=SOMMA(1;(2+3", "=SUM(1;(2+3))")]
    [InlineData("=A1&\"x", "=A1&\"x\"")]
    [InlineData("=SOMMA({1;2", "=SUM({1;2})")]
    public void Missing_endings_are_closed(string typed, string canonical) =>
        Assert.Equal(new FormulaEntry(canonical, true), Localization.Enter(typed, "it"));

    [Theory]
    [InlineData("=1+*2")]
    [InlineData("=SOMMA(1;2))")]
    [InlineData("=(")]
    public void Other_errors_are_not_accepted(string typed) => Assert.False(Localization.Enter(typed, "it").Parses);

    [Theory]
    [InlineData("it", "=SE.ERRORE(#RIF!;7)", "=IFERROR(#REF!;7)")]
    [InlineData("it", "=#N/D", "=#N/A")]
    [InlineData("it", "=#REF!-A2", "=#REF!-A2")]
    [InlineData("de", "=WENNFEHLER(#NV;1)", "=IFERROR(#N/A;1)")]
    [InlineData("es", "=#¿NOMBRE?", "=#NAME?")]
    [InlineData("fr", "=#NOMBRE!+1", "=#NUM!+1")]
    [InlineData("en", "=#N/A", "=#N/A")]
    public void Localized_errors_become_canonical(string language, string typed, string canonical) =>
        Assert.Equal(canonical, Localization.ToCanonical(typed, language));

    [Theory]
    [InlineData("it", "=IFERROR(#REF!-A2;\"#REF!\")", "=SE.ERRORE(#RIF!-A2;\"#REF!\")")]
    [InlineData("es", "=#N/A+#VALUE!", "=#N/A+#¡VALOR!")]
    public void Errors_are_shown_in_the_language(string language, string canonical, string shown) =>
        Assert.Equal(shown, Localization.ToDisplay(canonical, language));

    [Fact]
    public void An_unreadable_formula_shows_an_error_instead_of_the_old_value()
    {
        var (book, engine) = Fresh();
        engine.SetValue(At("A1"), CellValue.Number(55));

        engine.SetFormula(At("A1"), "=1+*2");
        Assert.Equal(CellError.Name, book.Sheets[0][A("A1")].Value.Error);

        book.Sheets[0][A("B1")] = new Cell { Formula = "=2*/3" };
        Assert.Equal(CellError.Name, book.Sheets[0][A("B1")].Value.Error);

        engine.RecalculateAll();
        Assert.Equal("=1+*2", book.Sheets[0][A("A1")].Formula);
        Assert.Equal(CellError.Name, book.Sheets[0][A("A1")].Value.Error);
    }

    [Fact]
    public void Replacing_never_makes_a_formula_unreadable()
    {
        var (book, engine) = Fresh();
        engine.SetFormula(At("A1"), "=1+2");
        var refused = new List<CellAddress>();

        var replaced = new SheetSearch().ReplaceAll(book.Sheets[0], "+", "+*", new SearchOptions { SearchFormulas = true, FormulaRefused = refused.Add });

        Assert.Equal(0, replaced);
        Assert.Equal([A("A1")], refused);
        Assert.Equal("=1+2", book.Sheets[0][A("A1")].Formula);
    }

    [Theory]
    [InlineData("=ABS(B1:B4)", "=ABS(@B1:B4)")]
    [InlineData("=LEFT(B1:B4;2)", "=LEFT(@B1:B4;2)")]
    [InlineData("=VLOOKUP(B1:B4;C1:D9;2;FALSE)", "=VLOOKUP(@B1:B4;C1:D9;2;FALSE)")]
    [InlineData("=SUMPRODUCT(B1:B4*C1:C4)", "=SUMPRODUCT(B1:B4*C1:C4)")]
    [InlineData("=SUM(B1:B4)", "=SUM(B1:B4)")]
    public void Ranges_in_scalar_positions_show_their_at(string formula, string expected) =>
        Assert.Equal(expected, new ImplicitIntersectionText(Services.GetRequiredService<IFunctionRegistry>()).Explicit(formula).Replace(" ", string.Empty, StringComparison.Ordinal));

    [Fact]
    public void Stored_values_are_kept_until_asked_in_manual_mode_and_computed_before_saving()
    {
        var (book, engine) = Fresh();
        book.Calculation = book.Calculation with { ManualCalculation = true };
        var sheet = book.Sheets[0];
        sheet[A("A1")] = new Cell { Value = CellValue.Number(1) };
        sheet[A("B1")] = new Cell { Formula = "=A1+1", Value = CellValue.Number(99) };
        sheet[A("C1")] = new Cell { Formula = "=A1+4" };

        engine.AdoptStoredValues(CancellationToken.None);
        Assert.Equal(99, engine.GetValue(At("B1")).AsNumber());
        Assert.Equal(5, engine.GetValue(At("C1")).AsNumber());
        engine.RecalculateBeforeSave();
        Assert.Equal(99, engine.GetValue(At("B1")).AsNumber());

        engine.SetValue(At("A1"), CellValue.Number(10));
        engine.RecalculateBeforeSave();
        Assert.Equal(11, sheet[A("B1")].Value.AsNumber());

        book.Calculation = book.Calculation with { CalculatesBeforeSave = false };
        engine.SetValue(At("A1"), CellValue.Number(20));
        engine.RecalculateBeforeSave();
        Assert.Equal(11, sheet[A("B1")].Value.AsNumber());
    }

    [Fact]
    public void Totals_follow_the_format_given_to_their_cells()
    {
        var (book, engine) = Fresh();
        var sheet = book.Sheets[0];
        engine.SetValue(At("A1"), CellValue.Number(2.5));
        engine.SetFormula(At("A2"), "=SUM(A1:A1)");
        engine.SetFormula(At("A3"), "=A2");
        var format = book.NumberFormats.Register("#,##0.00 \"€\"");

        sheet.SetStyle(A("A1"), book.Styles.Intern(book.Styles.Get(0) with { NumberFormatId = format }));

        Assert.Equal(format, sheet.ShownFormatIdAt(A("A2"), book.Styles));
        Assert.Equal(format, sheet.ShownFormatIdAt(A("A3"), book.Styles));
        sheet.SetOwnStyle(A("A1"), null);
        Assert.Equal(0, sheet.ShownFormatIdAt(A("A3"), book.Styles));
    }

    [Fact]
    public void Hidden_formulas_and_contents_do_not_leave_a_protected_sheet()
    {
        var (book, engine) = Fresh();
        var sheet = book.Sheets[0];
        engine.SetFormula(At("A1"), "=1+1");
        engine.SetFormula(At("B1"), "=2+2");
        sheet.SetStyle(A("A1"), book.Styles.Intern(book.Styles.Get(0) with { HideFormula = true }));
        sheet.SetStyle(A("B1"), book.Styles.Intern(book.Styles.Get(0) with { HideAll = true }));
        var range = new CellRange(A("A1"), A("B1"));
        Assert.Equal("=1+1", new SheetClipboard().Copy(sheet, range).Cells[0].Cell.Formula);

        sheet.Protection = new SheetProtection { IsEnabled = true };
        var copied = new SheetClipboard().Copy(sheet, range).Cells;

        Assert.Null(copied[0].Cell.Formula);
        Assert.Equal(2, copied[0].Cell.Value.AsNumber());
        Assert.Null(copied[1].Cell.Formula);
        Assert.True(copied[1].Cell.Value.IsEmpty);
        Assert.Empty(new SheetSearch().FindAll(sheet, "+", new SearchOptions { SearchFormulas = true }));
    }

    [Theory]
    [InlineData("#,##0.00 \"€\"")]
    [InlineData("#,##0.00 [$€]")]
    [InlineData("#,##0.00 [$€-410]")]
    [InlineData("#,##0.00\" €\"")]
    [InlineData("#,##0.00\\ \"€\"")]
    public void Every_spelling_of_the_euro_format_is_currency(string code)
    {
        var choice = new NumberFormatDesigner().Recognize(code);

        Assert.Equal(NumberCategory.Currency, choice.Category);
        Assert.Equal("€", choice.Currency.Symbol);
    }
}
