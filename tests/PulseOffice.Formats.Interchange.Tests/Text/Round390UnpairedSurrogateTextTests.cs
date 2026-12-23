using System.Text;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests.Text;

public sealed class Round390UnpairedSurrogateTextTests
{
    private const string Cut = "a\uDE00ß";

    [Fact]
    public void The_shared_rule_keeps_pairs_and_replaces_lone_surrogates()
    {
        var rule = new XmlTextCharacters();
        (string Text, string Valid)[] cases =
        [
            ("a\uDE00ß", "a\uFFFDß"),
            ("a\uD83Dß", "a\uFFFDß"),
            ("😀\uD83D", "😀\uFFFD"),
            ("😀ß", "😀ß"),
            ("a\u0001b", "ab"),
        ];

        foreach (var (text, valid) in cases)
        {
            Assert.Equal(valid, rule.Valid(text));
            Assert.Equal(text == valid, rule.IsValid(text));
        }
    }

    [Fact]
    public void Html_and_rtf_write_a_document_with_a_lone_surrogate()
    {
        var interchange = new TextInterchange();
        var document = new TextDocument();
        document.Body.Add(new ParagraphBlock(document.NextId("p"), new TextParagraph(Cut)));

        Assert.Contains("a\uFFFD", Encoding.UTF8.GetString(TextInterchange.Bytes(document, interchange.HtmlWriter)), StringComparison.Ordinal);
        Assert.Contains("a\\u", Encoding.ASCII.GetString(TextInterchange.Bytes(document, interchange.RtfWriter)), StringComparison.Ordinal);
    }

    [Fact]
    public void Csv_writes_a_lone_surrogate_as_the_replacement_character()
    {
        var workbook = new Workbook();
        workbook.AddSheet("S").SetValue(CellAddress.First, CellValue.Text(Cut));
        using var stream = new MemoryStream();

        new CsvSpreadsheetWriter(new DelimitedText()).Write(workbook, stream);

        Assert.Contains("a\uFFFDß", Encoding.UTF8.GetString(stream.ToArray()), StringComparison.Ordinal);
    }
}
