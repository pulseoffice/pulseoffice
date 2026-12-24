using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round403LabelCellsTests
{
    private static Workbook Book()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Dati");
        sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("Mese") };
        sheet[new CellAddress(0, 1)] = new Cell { Value = CellValue.Text("Vendite") };
        sheet[new CellAddress(0, 2)] = new Cell { Value = CellValue.Text("Nota") };
        for (var row = 1; row <= 2; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text($"M{row}") };
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row * 10) };
            sheet[new CellAddress(row, 2)] = new Cell { Value = CellValue.Text(row == 1 ? "basso" : "alto") };
        }
        var chart = new ChartDefinition
        {
            Id = "grafico1", Type = ChartType.Column, SourceSheet = "Dati", SourceRange = "A1:B3",
            ShowDataLabels = true,
            DataLabels = ChartDataLabelOptions.ValuesOnly with { ShowValue = false, ShowCellRange = true },
        }.WithSeriesFormat(0, ChartSeriesFormat.Plain with { LabelCells = new ChartLabelCells("Dati!C2:C3", []) });
        sheet.Objects.Add(new PlacedObject { Id = chart.Id, Content = chart, Anchor = new CellAddress(5, 0) });
        return workbook;
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("ods")]
    public void Labels_taken_from_cells_survive_both_formats_with_their_texts(string format)
    {
        using var stream = new MemoryStream();
        if (format == "xlsx") new XlsxWriter().Write(Book(), stream);
        else new OdsWriter().Write(Book(), stream);
        stream.Position = 0;

        var result = format == "xlsx" ? new XlsxReader().Read(stream) : new OdsReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        var chart = Assert.IsType<ChartDefinition>(Assert.Single(result.Value!.Sheets[0].Objects).Content);

        Assert.True(chart.DataLabels.ShowCellRange);
        var cells = chart.SeriesFormat(0).LabelCells;
        Assert.NotNull(cells);
        Assert.Equal(["basso", "alto"], cells!.Texts);
        Assert.Contains("C2", cells.Reference, StringComparison.Ordinal);
    }

    [Fact]
    public void Xlsx_writes_the_2012_data_label_range_extension()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Book(), stream);
        stream.Position = 0;
        using var package = SpreadsheetDocument.Open(stream, false);
        var part = package.WorkbookPart!.WorksheetParts.Single().DrawingsPart!.ChartParts.Single();
        using var reader = new StreamReader(part.GetStream());
        var xml = reader.ReadToEnd();

        Assert.Contains("datalabelsRange", xml, StringComparison.Ordinal);
        Assert.Contains("showDataLabelsRange", xml, StringComparison.Ordinal);
        Assert.Contains("Dati!", xml, StringComparison.Ordinal);
    }
}
