using System.Text;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Text;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests;

public sealed class Round418LineEndingTests
{
    [Theory]
    [InlineData("uno\r\ndue\r\ntre\n", "uno\r\ndue\r\ntre\r\n")]
    [InlineData("uno\ndue\n", "uno\ndue\n")]
    [InlineData("uno\rdue\r", "uno\rdue\r")]
    [InlineData("uno", "uno\n")]
    public void A_text_file_is_written_with_the_line_endings_it_was_read_with(string text, string expected)
    {
        var formats = new Text.TextInterchange();
        var document = formats.PlainReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(text))).Value!;
        using var written = new MemoryStream();

        Assert.True(formats.PlainWriter.Write(document.Clone(), written).Succeeded);

        Assert.Equal(expected, Encoding.UTF8.GetString(written.ToArray()));
    }

    [Theory]
    [InlineData("a,b\n1,2\n", "\n")]
    [InlineData("a,b\r\n1,2\r\n", "\r\n")]
    [InlineData("a,\"x\ny\nz\"\r\n1,2\r\n", "\r\n")]
    [InlineData("a,b", "\r\n")]
    public void A_csv_file_reports_the_line_endings_between_its_rows(string text, string expected)
    {
        var delimited = new DelimitedText();
        var reader = new CsvSpreadsheetReader(delimited, new CsvValueReader(), new CsvSniffer(delimited));

        Assert.Equal(expected, reader.Detect(new MemoryStream(Encoding.UTF8.GetBytes(text))).LineEnding);
    }

    [Fact]
    public void No_ending_at_all_is_no_preference() => Assert.Null(new LineEndings().Prevailing("single line"));
}
