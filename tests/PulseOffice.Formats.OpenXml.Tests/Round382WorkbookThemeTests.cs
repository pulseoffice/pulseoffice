using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;
using C = DocumentFormat.OpenXml.Drawing.Charts;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round382WorkbookThemeTests
{
    private static Workbook Warm()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Sales"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("Jan"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(10));
        sheet.Objects.Add(new PlacedObject
        {
            Id = "c",
            Anchor = new CellAddress(0, 4),
            Content = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = sheet.Name, SourceRange = "A1:B2" },
        });
        new SheetThemeApplier(new CellStyleDelta()).Apply(workbook, new PulseOffice.Document.Themes.ThemePalettes().Find("warm")!);
        return workbook;
    }

    [Fact]
    public void Charts_take_the_workbook_theme_accents()
    {
        var workbook = Warm();
        var data = new ChartDataExtractor().Extract(workbook, (ChartDefinition)workbook.Sheets[0].Objects[0].Content);

        Assert.Equal("#C2410C", data.Series[0].ColorHex);
    }

    [Fact]
    public void The_xlsx_theme_is_the_whole_workbook_scheme_and_series_use_its_accents()
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(Warm(), stream);
        stream.Position = 0;
        using var document = SpreadsheetDocument.Open(stream, false);
        var scheme = document.WorkbookPart!.ThemePart!.Theme!.ThemeElements!.ColorScheme!;

        Assert.Equal("CA8A04", scheme.Accent4Color!.GetFirstChild<A.RgbColorModelHex>()!.Val!.Value);
        Assert.NotEqual("Office", scheme.Name!.Value);
        var series = document.WorkbookPart.WorksheetParts.Single().DrawingsPart!.ChartParts.Single().ChartSpace!.Descendants<C.BarChartSeries>().Single();
        Assert.NotNull(series.GetFirstChild<C.ChartShapeProperties>()!.Descendants<A.SchemeColor>().FirstOrDefault());
    }
}
