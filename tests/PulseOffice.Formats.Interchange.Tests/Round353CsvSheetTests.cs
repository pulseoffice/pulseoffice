using System.Text;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests;

public sealed class Round353CsvSheetTests
{
    private static Workbook TwoSheets()
    {
        var workbook = new Workbook();
        workbook.AddSheet("First").SetValue(new CellAddress(0, 0), CellValue.Text("uno"));
        var second = workbook.AddSheet("Second");
        second.SetValue(new CellAddress(0, 0), CellValue.Text("SECONDO"));
        second.SetValue(new CellAddress(0, 1), CellValue.Number(2.5));
        workbook.ActiveSheet = second;
        return workbook;
    }

    private static string Written(CsvSpreadsheetWriter writer, Workbook workbook)
    {
        using var stream = new MemoryStream();
        writer.Write(workbook, stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void Csv_saves_the_active_sheet_and_names_it()
    {
        var workbook = TwoSheets();
        var writer = new CsvSpreadsheetWriter(new DelimitedText());

        Assert.Equal("SECONDO,2.5\r\n", Written(writer, workbook));
        var loss = Assert.Single(writer.CheckFidelity(workbook).Losses, diagnostic => diagnostic.Code == "CSV001");
        Assert.Contains("Second", loss.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Chosen_options_set_separator_decimal_and_quoting()
    {
        var options = CsvOptions.Default with
        {
            Delimiter = DelimitedFormat.Semicolon with { AlwaysQuote = true },
            Culture = System.Globalization.CultureInfo.GetCultureInfo("it-IT"),
        };
        var writer = new CsvSpreadsheetWriter(new DelimitedText()).WithOptions(options);

        Assert.Equal("\"SECONDO\";\"2,5\"\r\n", Written(writer, TwoSheets()));
    }

    [Fact]
    public void Tab_separated_writer_keeps_its_format()
    {
        var writer = new CsvSpreadsheetWriter(new DelimitedText(), CsvOptions.Default with { Delimiter = DelimitedFormat.Tab }, CsvFormats.Text);

        Assert.Equal(CsvFormats.Text, writer.WithOptions(writer.Options).Format);
        Assert.Equal("SECONDO\t2.5\r\n", Written(writer, TwoSheets()));
    }
}
