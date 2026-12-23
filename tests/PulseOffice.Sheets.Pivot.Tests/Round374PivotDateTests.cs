using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round374PivotDateTests
{
    [Fact]
    public void The_snapshot_the_field_panel_reads_knows_a_date_column()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(CellAddress.First, CellValue.Text("Data"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Importo"));
        var date = workbook.NumberFormats.Register("dd/mm/yyyy");
        sheet.SetValue(new CellAddress(1, 0), CellValue.Number(46037));
        sheet.SetStyle(new CellAddress(1, 0), workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = date }));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(10));

        var snapshot = new SnapshotPivotSource(new RangePivotSource(sheet, new CellRange(CellAddress.First, new CellAddress(1, 1))));

        Assert.True(snapshot.IsDateColumn(0));
        Assert.False(snapshot.IsDateColumn(1));
    }

    [Fact]
    public void A_cached_source_takes_its_date_columns_from_the_cache() =>
        Assert.True(new CachedPivotSource(new PivotRecordCache { Headers = ["Day"], Records = [[CellValue.Number(1)]], DateColumns = [0] }).IsDateColumn(0));
}
