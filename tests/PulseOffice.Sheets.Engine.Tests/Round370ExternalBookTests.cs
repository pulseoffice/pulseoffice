using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round370ExternalBookTests(EngineFixture fixture) : IClassFixture<EngineFixture>
{
    private CellValue Evaluate(Workbook workbook, string formula)
    {
        var engine = fixture.CreateEngine(workbook);
        engine.SetFormula(new SheetCell(0, CellAddress.First), formula);
        return engine.GetValue(new SheetCell(0, CellAddress.First));
    }

    private static Workbook Linked()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.ExternalBooks.Book("/data/prot.xlsx").Sheet("Tabelle1");
        sheet.Cells[new CellAddress(1, 3)] = CellValue.Number(10);
        sheet.Cells[new CellAddress(2, 3)] = CellValue.Number(5);
        return workbook;
    }

    [Theory]
    [InlineData("='[/data/prot.xlsx]Tabelle1'.D2*2")]
    [InlineData("='/data/[prot.xlsx]Tabelle1'!$D$2*2")]
    [InlineData("='/data/prot.xlsx'#$Tabelle1.D2*2")]
    public void External_references_read_the_cached_values(string formula)
    {
        Assert.Equal(20, Evaluate(Linked(), formula).AsNumber());
    }

    [Fact]
    public void A_range_of_another_workbook_sums_its_cached_cells()
    {
        Assert.Equal(15, Evaluate(Linked(), "=SUM('[/data/prot.xlsx]Tabelle1'.D2:D3)").AsNumber());
    }

    [Fact]
    public void A_workbook_never_read_gives_a_reference_error()
    {
        Assert.Equal(CellError.Reference, Evaluate(Workbook.CreateDefault(), "='[/data/other.xlsx]S'.A1").Error);
    }

    [Fact]
    public void Links_are_listed_moved_and_broken()
    {
        var workbook = Linked();
        var engine = fixture.CreateEngine(workbook);
        engine.SetFormula(new SheetCell(0, CellAddress.First), "='[/data/prot.xlsx]Tabelle1'.D2*2");
        var links = new ExternalBookLinks();

        Assert.Equal(1, Assert.Single(links.Uses(workbook)).Formulas);
        Assert.Equal(1, links.ChangeSource(workbook, "/data/prot.xlsx", "/data/new.xlsx"));
        Assert.Contains("[/data/new.xlsx]", workbook.Sheets[0][CellAddress.First].Formula, StringComparison.Ordinal);
        Assert.Equal(1, links.Break(workbook, "/data/new.xlsx"));
        Assert.Null(workbook.Sheets[0][CellAddress.First].Formula);
        Assert.Equal(0, workbook.ExternalBooks.Count);
    }
}
