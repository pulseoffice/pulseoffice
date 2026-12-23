using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round390ScenarioAreasFileTests
{
    private static readonly CellAddress J1 = new(0, 9);
    private static readonly CellAddress L5 = new(4, 11);

    [Fact]
    public void Xlsx_input_cells_that_are_not_adjacent_read_as_separate_areas()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Workbook(), stream);
        stream.Position = 0;

        var scenario = new XlsxReader().Read(stream).Value!.Sheets[0].Scenarios.Single();

        Assert.Equal([new CellRange(J1, J1), new CellRange(L5, L5)], scenario.Areas);
        Assert.False(scenario.Changes(new CellAddress(1, 9)));
    }

    [Fact]
    public void Ods_keeps_the_list_of_areas()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Workbook(), stream);
        stream.Position = 0;

        var scenario = new OdsReader().Read(stream).Value!.Sheets.SelectMany(sheet => sheet.Scenarios).Single();

        Assert.Equal([new CellRange(J1, J1), new CellRange(L5, L5)], scenario.Areas);
        Assert.Equal([J1, L5], scenario.Addresses.Order());
        Assert.Equal(9, scenario.CellAt(L5).Value.AsNumber());
    }

    private static Workbook Workbook()
    {
        var workbook = new Workbook();
        workbook.AddSheet("S").Scenarios.Add(new Scenario
        {
            Name = "Two",
            Range = new CellRange(J1, L5),
            Areas = [new CellRange(J1, J1), new CellRange(L5, L5)],
            Values = new Dictionary<CellAddress, CellValue> { [J1] = CellValue.Number(5), [L5] = CellValue.Number(9) },
        });
        return workbook;
    }
}
