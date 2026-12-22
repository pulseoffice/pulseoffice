using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round354XlsxDefaultStyleTests
{
    [Fact]
    public void The_first_cell_format_of_a_file_is_the_style_of_new_cells()
    {
        var workbook = new Workbook();
        workbook.Styles.ReplaceDefault(CellStyle.Default with { Font = CellStyle.Default.Font with { Family = "Calibri", Size = 11 } });
        workbook.AddSheet("Data").SetValue(new CellAddress(0, 0), CellValue.Number(1));
        using var xlsx = new MemoryStream();
        new XlsxWriter().Write(workbook, xlsx);
        xlsx.Position = 0;

        var read = new XlsxReader().Read(xlsx).Value!;

        Assert.Equal(11d, read.Styles.Get(StyleCatalog.DefaultStyleId).Font.Size);
        Assert.Equal(StyleCatalog.DefaultStyleId, read.Sheets[0].StyleIdAt(new CellAddress(0, 0)));
    }
}
