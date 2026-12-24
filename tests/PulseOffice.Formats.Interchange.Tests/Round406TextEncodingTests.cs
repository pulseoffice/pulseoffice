using System.Text;
using PulseOffice.Formats.Interchange.Tests.Text;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests;

public sealed class Round406TextEncodingTests
{
    private readonly CodePages _codePages = new();

    [Fact]
    public void Csv_in_a_code_page_declares_the_characters_it_cannot_hold_and_writes_them_as_question_marks_not_look_alikes()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Dati").SetValue(new CellAddress(0, 0), CellValue.Text("Ω中€"));
        var writer = new CsvSpreadsheetWriter(new DelimitedText(), CsvOptions.Default with { Encoding = _codePages.Get(1252) });

        var loss = Assert.Single(writer.CheckFidelity(workbook).Losses, diagnostic => diagnostic.Code == "CSV007");
        using var stream = new MemoryStream();
        writer.Write(workbook, stream);

        Assert.Equal(2, loss.Arguments[0] is string count ? int.Parse(count, System.Globalization.CultureInfo.InvariantCulture) : -1);
        Assert.Equal(new byte[] { 0x3F, 0x3F, 0x80 }, stream.ToArray()[..3]);
    }

    [Fact]
    public void Csv_in_utf8_declares_nothing_about_the_encoding()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Dati").SetValue(new CellAddress(0, 0), CellValue.Text("Ω中€"));

        Assert.DoesNotContain(new CsvSpreadsheetWriter(new DelimitedText()).CheckFidelity(workbook).Losses, diagnostic => diagnostic.Code == "CSV007");
    }

    [Fact]
    public void Plain_text_read_in_a_code_page_is_written_back_in_it_and_says_what_it_cannot_hold()
    {
        var formats = new TextInterchange();
        var legacy = _codePages.Get(1252).GetBytes("Perché costa 5 €\n");
        var document = TextInterchange.Read(legacy, formats.PlainReader);

        Assert.Equal(legacy, TextInterchange.Bytes(document, formats.PlainWriter));
        Assert.DoesNotContain(formats.PlainWriter.CheckFidelity(document).Losses, diagnostic => diagnostic.Code == "TXT003");

        var greek = TextInterchange.Read(Encoding.UTF8.GetBytes("Ω\n"), formats.PlainReader);
        greek.TextEncoding = document.TextEncoding;
        Assert.Contains(formats.PlainWriter.CheckFidelity(greek).Losses, diagnostic => diagnostic.Code == "TXT003");
        Assert.Equal("?\n", Encoding.ASCII.GetString(TextInterchange.Bytes(greek, formats.PlainWriter)));
    }

    [Fact]
    public void Html_of_a_document_without_title_or_heading_is_titled_after_its_file()
    {
        var formats = new TextInterchange();
        var document = TextInterchange.Read(Encoding.UTF8.GetBytes("corpo\n"), formats.PlainReader);
        document.FileName = "Senza titolo 1";

        var html = Encoding.UTF8.GetString(TextInterchange.Bytes(document, formats.HtmlWriter));

        Assert.Contains("<title>Senza titolo 1</title>", html, StringComparison.Ordinal);
    }
}
