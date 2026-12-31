using PulseOffice.Charts;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class CombinedChartGroupTests
{
    private const int Series = 4;

    private static Workbook Book(params ChartType[] types)
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        for (var column = 1; column <= Series; column++) sheet[new CellAddress(0, column)] = new Cell { Value = CellValue.Text($"S{column}") };
        for (var row = 1; row <= 3; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text($"C{row}") };
            for (var column = 1; column <= Series; column++) sheet[new CellAddress(row, column)] = new Cell { Value = CellValue.Number(row * 10 + column) };
        }
        var chart = new ChartDefinition { Id = "chart", Type = ChartType.ColumnLine, SourceSheet = "Data", SourceRange = "A1:E4", SeriesTypes = types };
        sheet.Objects.Add(new PlacedObject { Id = chart.Id, Content = chart, Anchor = new CellAddress(6, 0) });
        return workbook;
    }

    private static ChartDefinition Crossed(Workbook workbook, bool ods)
    {
        using var stream = new MemoryStream();
        if (ods) new OdsWriter().Write(workbook, stream);
        else new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = ods ? new OdsReader().Read(stream) : new XlsxReader().Read(stream);
        Assert.True(read.Succeeded, string.Join("; ", read.Diagnostics));
        return Assert.IsType<ChartDefinition>(Assert.Single(read.Value!.Sheets[0].Objects).Content);
    }

    public static TheoryData<bool, ChartType[]> Combinations()
    {
        var data = new TheoryData<bool, ChartType[]>();
        foreach (var ods in new[] { false, true })
        {
            data.Add(ods, [ChartType.StackedColumn, ChartType.StackedColumn, ChartType.Column, ChartType.Line]);
            data.Add(ods, [ChartType.PercentStackedBar, ChartType.PercentStackedBar, ChartType.Line, ChartType.SteppedLine]);
            data.Add(ods, [ChartType.Column, ChartType.StockHighLowClose, ChartType.StockHighLowClose, ChartType.StockHighLowClose]);
            data.Add(ods, [ChartType.Column, ChartType.Line, ChartType.Pie, ChartType.Doughnut]);
            data.Add(ods, [ChartType.Column, ChartType.Radar, ChartType.StackedArea, ChartType.StackedArea]);
            data.Add(ods, [ChartType.Column, ChartType.StackedColumn, ChartType.StackedColumn, ChartType.Column]);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Combinations))]
    public void Every_group_of_a_combined_chart_crosses_the_file(bool ods, ChartType[] types)
    {
        var read = Crossed(Book(types), ods);

        Assert.Equal(ChartType.ColumnLine, read.Type);
        Assert.Equal(types, read.SeriesTypes);
        Assert.Equal(0, read.LeftOutSeries);
    }

    [Fact]
    public void What_one_format_cannot_say_is_declared()
    {
        var stepped = Book(ChartType.Column, ChartType.SteppedLine);
        var mixed = Book(ChartType.StackedColumn, ChartType.Column);
        var plain = Book(ChartType.StackedColumn, ChartType.StackedColumn, ChartType.StackedColumn, ChartType.Line);

        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(stepped).Losses, loss => loss.Code == "XLSX087");
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(plain).Losses, loss => loss.Code == "XLSX087");
        Assert.Contains(new OdsSpreadsheetWriter().CheckFidelity(mixed).Losses, loss => loss.Code == "ODF021");
        Assert.DoesNotContain(new OdsSpreadsheetWriter().CheckFidelity(plain).Losses, loss => loss.Code == "ODF021");
    }

    [Fact]
    public void Chart_settings_carry_series_types_points_labels_and_horizontal_error_bars()
    {
        var mapper = new ChartSettingsMapper();
        var chart = new ChartDefinition { Id = "c", Type = ChartType.ColumnLine, SourceSheet = "S", SourceRange = "A1:C3" };
        var format = new ChartSeriesFormat { XErrorBars = new ChartErrorBars(ErrorBarKind.FixedValue, 2), LabelCells = new ChartLabelCells("S!A1:A2", []) }
            .WithPoint(new ChartPointFormat(1) { ColorHex = "#112233" });

        var applied = mapper.Apply(chart, mapper.From(chart) with { SeriesTypes = [ChartType.StackedColumn, ChartType.Pie], SeriesFormats = [format] });

        Assert.Equal([ChartType.StackedColumn, ChartType.Pie], applied.SeriesTypes);
        Assert.Equal(format, applied.SeriesFormat(0));
        Assert.Equal(applied.SeriesTypes, mapper.From(applied).SeriesTypes);
    }
}
