using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round374LedgerTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private readonly FormulaLocalization _localization = new(new FormulaParser(), new FunctionNameVocabulary());

    [Theory]
    [InlineData("it", "=Foglio1!K6", "=Foglio1.K6")]
    [InlineData("it", "=SOMMA(Foglio1!$K$6:K7)", "=SUM(Foglio1.$K$6:K7)")]
    [InlineData("en", "='My Sheet'!A1+Sheet2!A:A", "='My Sheet'.A1+Sheet2.A:A")]
    [InlineData("it", "=[src.xlsx]src!A1*2", "='[src.xlsx]src'.A1*2")]
    [InlineData("it", "='/data/[src.xlsx]src'!B1", "='[/data/src.xlsx]src'.B1")]
    [InlineData("en", "=\"a!b\"&#REF!", "=\"a!b\"&#REF!")]
    public void An_unquoted_or_bang_sheet_reference_is_stored_in_the_canonical_form(string language, string typed, string canonical) =>
        Assert.Equal(canonical, _localization.ToCanonical(typed, language));

    [Fact]
    public void The_lexer_reads_an_unquoted_bang_sheet_reference()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][new CellAddress(5, 10)] = new Cell { Value = CellValue.Number(3) };
        var engine = fixture.CreateEngine(workbook);
        engine.SetFormula(new SheetCell(0, CellAddress.First), "=Sheet1!K6*2");
        Assert.Equal(6, engine.GetValue(new SheetCell(0, CellAddress.First)).AsNumber());
    }

    [Fact]
    public void Every_spelling_of_an_external_reference_is_listed_moved_and_broken()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][CellAddress.First] = new Cell { Formula = "=[src.xlsx]src!A1*2", Value = CellValue.Number(84) };
        workbook.Sheets[0][new CellAddress(1, 0)] = new Cell { Formula = "='[src.xlsx]src'.B1", Value = CellValue.Number(7) };
        var links = new ExternalBookLinks();

        Assert.Equal(2, Assert.Single(links.Uses(workbook)).Formulas);
        Assert.Equal(2, links.ChangeSource(workbook, "src.xlsx", "new.xlsx"));
        Assert.Contains("[new.xlsx]src", workbook.Sheets[0][CellAddress.First].Formula, StringComparison.Ordinal);
        Assert.Equal(2, links.Break(workbook, "new.xlsx"));
        Assert.Null(workbook.Sheets[0][CellAddress.First].Formula);
    }

    [Theory]
    [InlineData(new[] { "Mario Rossi", "Anna Bianchi", "Luca Verdi" }, "Mario", new[] { null, "Anna", "Luca" })]
    [InlineData(new[] { "Mario Rossi", "Anna Bianchi", "Luca Verdi" }, "M. ROSSI", new[] { null, "A. BIANCHI", "L. VERDI" })]
    [InlineData(new[] { "Mario Rossi", "Anna Bianchi" }, "mario.rossi@example.com", new[] { null, "anna.bianchi@example.com" })]
    public void Flash_fill_infers_the_pattern_from_one_example(string[] sources, string example, string?[] expected)
    {
        var rows = sources.Select((source, index) => new FlashFillRow([source], index == 0 ? example : null)).ToList();
        Assert.Equal(expected, new FlashFillInference().Infer(rows));
    }

    [Fact]
    public void Flash_fill_plans_the_empty_cells_below_the_example_and_skips_a_header()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] names = ["Full name", "Mario Rossi", "Anna Bianchi", "Luca Verdi"];
        for (var row = 0; row < names.Length; row++) sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text(names[row]) };
        sheet[new CellAddress(0, 1)] = new Cell { Value = CellValue.Text("First") };
        sheet[new CellAddress(1, 1)] = new Cell { Value = CellValue.Text("Mario") };

        var plan = new FlashFill(new SheetRegions(), new FlashFillInference(), new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(System.Globalization.CultureInfo.InvariantCulture, DateTime.FromOADate)), new FlashFillValues(), new PulseOffice.Sheets.FilterColumnDates()).Plan(sheet, new CellAddress(2, 1));

        Assert.NotNull(plan);
        Assert.Equal("Anna", plan.Values[new CellAddress(2, 1)].AsText());
        Assert.Equal("Luca", plan.Values[new CellAddress(3, 1)].AsText());
        Assert.Equal(2, plan.Values.Count);
    }
}
