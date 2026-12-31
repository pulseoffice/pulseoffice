using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class ExternalNameLinkTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private static Workbook Source()
    {
        var source = Workbook.CreateDefault();
        source.Sheets[0].Name = "Prices";
        source.Sheets[0][new CellAddress(0, 3)] = new Cell { Value = CellValue.Number(10) };
        source.Sheets[0][new CellAddress(4, 3)] = new Cell { Value = CellValue.Number(5) };
        source.DefineName(new DefinedName("Vat.Rate", "Prices.$D$1"));
        source.DefineName(new DefinedName("Twice", "Vat.Rate*2"));
        source.DefineName(new DefinedName("Vat.Rate", "Prices.$D$5", "Prices"));
        return source;
    }

    private Workbook Linked(string formula)
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][CellAddress.First] = new Cell { Formula = formula };
        new ExternalBookLinks().Update(workbook, "src.xlsx", Source());
        return workbook;
    }

    private CellValue Evaluate(string formula)
    {
        var engine = fixture.CreateEngine(Linked(formula));
        engine.SetFormula(new SheetCell(0, CellAddress.First), formula);
        return engine.GetValue(new SheetCell(0, CellAddress.First));
    }

    [Theory]
    [InlineData("='[src.xlsx]'.Vat.Rate", 10)]
    [InlineData("='src.xlsx'!Vat.Rate", 10)]
    [InlineData("=src.xlsx!Vat.Rate+1", 11)]
    [InlineData("=[src.xlsx]!Twice", 20)]
    [InlineData("='[src.xlsx]Prices'!Vat.Rate", 5)]
    [InlineData("=SUM('[src.xlsx]Prices'!D:D)", 15)]
    [InlineData("=SUM('[src.xlsx]Prices'.$D:$D)", 15)]
    [InlineData("=SUM([src.xlsx]Prices!5:5)", 5)]
    public void Names_and_whole_lines_of_another_workbook_are_read(string formula, double expected) =>
        Assert.Equal(expected, Evaluate(formula).AsNumber());

    [Fact]
    public void A_name_the_other_workbook_does_not_have_is_a_name_error() =>
        Assert.Equal(CellError.Name, Evaluate("='[src.xlsx]Prices'!Missing").Error);

    [Fact]
    public void Links_to_names_change_source_and_break()
    {
        var workbook = Linked("='[src.xlsx]'.Twice");
        var links = new ExternalBookLinks();

        Assert.Equal(1, Assert.Single(links.Uses(workbook)).Formulas);
        Assert.Equal(1, links.ChangeSource(workbook, "src.xlsx", "new.xlsx"));
        Assert.Equal("='[new.xlsx]'.Twice", workbook.Sheets[0][CellAddress.First].Formula);
        Assert.Equal(1, links.Break(workbook, "new.xlsx"));
        Assert.Null(workbook.Sheets[0][CellAddress.First].Formula);
    }

    [Fact]
    public void A_defined_name_that_refers_to_another_workbook_is_a_link()
    {
        var workbook = Workbook.CreateDefault();
        workbook.DefineName(new DefinedName("Rate", "'[src.xlsx]Prices'.$D$1"));
        var links = new ExternalBookLinks();

        links.Update(workbook, "src.xlsx", Source());
        Assert.Equal(1, Assert.Single(links.Uses(workbook)).Formulas);
        links.Break(workbook, "src.xlsx");
        Assert.Equal("10", workbook.FindName("Rate")!.Expression);
    }

    [Fact]
    public void A_linked_file_that_moved_with_the_document_is_found_beside_it()
    {
        var paths = new ExternalBookPaths();
        var root = Path.GetFullPath(Path.DirectorySeparatorChar + "new");
        var old = Path.GetFullPath(Path.Combine(Path.DirectorySeparatorChar + "old", "data", "src.xlsx"));
        var moved = Path.Combine(root, "data", "src.xlsx");

        Assert.Equal(moved, paths.PathOf(old, root, path => path == moved));
        Assert.Equal(old, paths.PathOf(old, root, path => path == old || path == moved));
        Assert.Equal(old, paths.PathOf(old, root, _ => false));
        Assert.Equal("data/src.xlsx", paths.Localized(new Uri(moved).AbsoluteUri, root, StringComparison.Ordinal));
        Assert.Null(paths.Localized(old, root, StringComparison.Ordinal));
    }
}
