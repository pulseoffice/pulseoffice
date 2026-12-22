using System.Text;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests;

public sealed class Round341CsvTruncationTests
{
    [Fact]
    public void A_row_wider_than_the_sheet_is_read_with_a_truncation_warning()
    {
        var delimited = new DelimitedText();
        var reader = new CsvSpreadsheetReader(delimited, new CsvValueReader(), new CsvSniffer(delimited));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(string.Join(",", Enumerable.Repeat("1", CellAddress.MaxColumns + 1)) + "\n"));

        var result = reader.Read(stream);

        Assert.True(result.Succeeded);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "CSV006");
    }

    [Fact]
    public void A_file_within_the_sheet_has_no_truncation_warning()
    {
        var delimited = new DelimitedText();
        var reader = new CsvSpreadsheetReader(delimited, new CsvValueReader(), new CsvSniffer(delimited));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("a,b\n1,2\n"));

        Assert.DoesNotContain(reader.Read(stream).Diagnostics, diagnostic => diagnostic.Code == "CSV006");
    }
}
