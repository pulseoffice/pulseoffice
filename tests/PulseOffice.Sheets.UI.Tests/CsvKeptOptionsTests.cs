using System.Globalization;
using System.Text;
using PulseOffice.Formats.Interchange;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class CsvKeptOptionsTests
{
    private static readonly DelimitedText Delimited = new();

    private static byte[] Saved(byte[] file, string own, Action<Worksheet>? edit = null)
    {
        var reader = new CsvSpreadsheetReader(Delimited, new CsvValueReader(), new CsvSniffer(Delimited));
        var detected = reader.Detect(new MemoryStream(file));
        var workbook = reader.WithOptions(detected).Read(new MemoryStream(file)).Value!;
        edit?.Invoke(workbook.Sheets[0]);
        var defaults = new CsvExportDefaults(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo(own))).For(CsvFormats.Csv);
        var output = new MemoryStream();
        new CsvSpreadsheetWriter(Delimited).WithOptions(new CsvKeptOptions().For(detected, detected, defaults)).Write(workbook, output);
        return output.ToArray();
    }

    [Theory]
    [InlineData("name;price\nBolt;1,5\n", "en-US")]
    [InlineData("name,price\r\nBolt,1.5\r\n", "it-IT")]
    [InlineData("\"name\";\"price\"\r\n\"Bolt\";\"1,5\"\r\n", "en-US")]
    [InlineData("\"name\",\"price\"\n\"Bolt\",1.5\n", "it-IT")]
    [InlineData("name\tprice\nBolt\t1,5\n", "en-US")]
    [InlineData("name|price\nBolt|2\n", "it-IT")]
    public void An_opened_file_is_saved_as_it_was(string text, string own) =>
        Assert.Equal(text, Encoding.UTF8.GetString(Saved(Encoding.UTF8.GetBytes(text), own)));

    [Fact]
    public void The_encoding_and_its_mark_are_kept()
    {
        byte[] marked = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("città;1,5\n")];
        var windows = new CodePages().Get(1252).GetBytes("città;1,5\n");

        Assert.Equal(marked, Saved(marked, "en-US"));
        Assert.Equal(windows, Saved(windows, "en-US"));
    }

    [Theory]
    [InlineData("a;1\n", "it-IT", "a;1,5\n")]
    [InlineData("a,1\n", "it-IT", "a,1.5\n")]
    [InlineData("a;1\n", "en-US", "a;1.5\n")]
    public void A_file_without_decimals_takes_the_users_own_when_its_separator_allows(string text, string own, string expected) =>
        Assert.Equal(expected, Encoding.UTF8.GetString(Saved(Encoding.UTF8.GetBytes(text), own, sheet => sheet.SetValue(new CellAddress(0, 1), CellValue.Number(1.5)))));

    [Fact]
    public void Characters_the_kept_encoding_cannot_hold_are_declared()
    {
        var file = new CodePages().Get(1252).GetBytes("città;1,5\n");
        var detected = new CsvSpreadsheetReader(Delimited, new CsvValueReader(), new CsvSniffer(Delimited)).Detect(new MemoryStream(file));
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].SetValue(CellAddress.First, CellValue.Text("Жук"));

        var losses = new CsvSpreadsheetWriter(Delimited).WithOptions(new CsvKeptOptions().For(detected, detected, CsvOptions.Default)).CheckFidelity(workbook).Losses;

        Assert.Contains(losses, loss => loss.Code == "CSV007" && loss.DestroysContent);
    }
}
