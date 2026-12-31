using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class LimitsSelectionAreasTests
{
    private static Workbook Through(Workbook source, bool xlsx)
    {
        using var stream = new MemoryStream();
        if (xlsx) new XlsxWriter().Write(source, stream);
        else new OdsWriter().Write(source, stream);
        stream.Position = 0;
        return (xlsx ? new XlsxReader().Read(stream) : new OdsReader().Read(stream)).Value!;
    }

    private static CellRange R(string text)
    {
        Assert.True(CellRange.TryParseA1(text, out var range));
        return range;
    }

    [Fact]
    public void Several_selected_areas_come_back_from_a_workbook()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Cursor = new SheetCursor(R("D4").Start, R("D4:E5"), CellAddress.First) { Others = [R("A1:B2"), R("G1")] };

        var cursor = Through(workbook, xlsx: true).Sheets[0].Cursor;

        Assert.Equal([R("A1:B2"), R("G1"), R("D4:E5")], cursor.Areas);
        Assert.Equal(R("D4").Start, cursor.Active);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Names_and_formulas_of_unions_survive_both_formats(bool xlsx)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0].Name;
        var union = $"{sheet}.$A$1:$A$2~{sheet}.$C$1";
        workbook.DefineName(new DefinedName("Both", union));
        workbook.Sheets[0][R("E1").Start] = new Cell { Formula = "=AREAS(A1~B2:C3)" };
        workbook.Sheets[0][R("E2").Start] = new Cell { Formula = "=AREAS(Both~D1)" };

        var read = Through(workbook, xlsx);

        Assert.Equal(union, read.FindName("Both")!.Expression);
        Assert.Equal("=AREAS(A1~B2:C3)", read.Sheets[0][R("E1").Start].Formula);
        Assert.Equal("=AREAS(Both~D1)", read.Sheets[0][R("E2").Start].Formula);
    }

    [Fact]
    public void A_name_of_several_areas_is_written_as_a_plain_list()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0].Name;
        workbook.DefineName(new DefinedName("Both", $"{sheet}.$A$1~{sheet}.$C$1"));
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        using var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(stream, false);

        Assert.Equal($"{sheet}!$A$1,{sheet}!$C$1", document.WorkbookPart!.Workbook!.DefinedNames!.InnerText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_table_look_read_back_from_a_file_still_changes_under_the_formats_of_its_cells(bool xlsx)
    {
        var workbook = Workbook.CreateDefault();
        var presets = new PulseOffice.Document.Tables.TableStylePresets();
        var layer = new PulseOffice.Sheets.Styling.TableLookLayer(presets);
        foreach (var address in R("A1:B4").Cells()) workbook.Sheets[0][address] = new Cell { Value = PulseOffice.Sheets.Values.CellValue.Text("x" + address.ToA1()) };
        var blue = new DatabaseRange { Name = "T", SheetIndex = 0, Range = R("A1:B4"), StyleName = "boxListBlue", Banding = PulseOffice.Document.Tables.TableBanding.Standard };
        workbook.Sheets[0].SetStyle(R("A3").Start, workbook.Styles.Intern(PulseOffice.Sheets.Styling.CellStyle.Default with { BackgroundHex = "#ABCDEF" }));
        layer.Lay(workbook, null, blue);
        workbook.DatabaseRanges.Define(blue);

        var read = Through(workbook, xlsx);
        var table = read.DatabaseRanges.Find("T")!;
        layer.Lay(read, table, table with { StyleName = "boxListRed" });

        PulseOffice.Sheets.Styling.CellStyle At(string cell) => read.Styles.Get(read.Sheets[0].StyleIdAt(R(cell).Start));
        Assert.Equal("#DC2626", At("B1").BackgroundHex, ignoreCase: true);
        Assert.Equal("#FEE2E2", At("B3").BackgroundHex, ignoreCase: true);
        Assert.Equal("#ABCDEF", At("A3").BackgroundHex, ignoreCase: true);
        Assert.Equal("#DC2626", At("B3").Borders.Bottom.ColorHex, ignoreCase: true);
    }
}
