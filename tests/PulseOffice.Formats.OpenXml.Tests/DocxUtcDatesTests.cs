using System.Text;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DocxUtcDatesTests
{
    private const string Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Utc = "http://schemas.microsoft.com/office/word/2023/wordml/word16du";

    private readonly DocxComposer _docx = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    [Fact]
    public void A_tracked_insertion_takes_its_time_from_the_utc_extension_attribute()
    {
        using var source = new MemoryStream();
        using (var package = WordprocessingDocument.Create(source, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
            Feed(package.AddMainDocumentPart(), $"<w:document xmlns:w=\"{Word}\" xmlns:w16du=\"{Utc}\"><w:body><w:p><w:ins w:id=\"1\" w:author=\"a\" w:date=\"2026-03-01T12:00:00Z\" w16du:dateUtc=\"2026-03-01T11:00:00Z\"><w:r><w:t>x</w:t></w:r></w:ins></w:p></w:body></w:document>");
        source.Position = 0;

        var change = Assert.Single(_docx.Reader(DocxFlavour.Document).Read(source).Value!.Changes.All);

        Assert.Equal(new DateTimeOffset(2026, 3, 1, 11, 0, 0, TimeSpan.Zero), change.Date);
    }

    [Fact]
    public void Written_dates_are_local_with_the_true_utc_beside_them_as_word_writes_them()
    {
        using var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            Feed(main, $"<w:document xmlns:w=\"{Word}\"><w:body><w:p><w:ins w:id=\"1\" w:author=\"a\" w:date=\"2026-03-01T11:00:00Z\"><w:r><w:t>x</w:t></w:r></w:ins></w:p></w:body></w:document>");
            new DocxUtcDates(TimeZoneInfo.CreateCustomTimeZone("plus2", TimeSpan.FromHours(2), "plus2", "plus2")).Mark(main);
            var inserted = main.Document!.Descendants<DocumentFormat.OpenXml.Wordprocessing.InsertedRun>().Single();
            Assert.Equal("2026-03-01T13:00:00Z", inserted.Date!.InnerText);
            Assert.Equal("2026-03-01T11:00:00Z", inserted.GetAttribute("dateUtc", Utc).Value);
            Assert.Contains("w16du", main.Document.MCAttributes!.Ignorable!.Value!);
        }
    }

    [Fact]
    public void A_comment_time_survives_a_docx_round_trip_through_the_extensible_part()
    {
        var moment = new DateTimeOffset(2026, 3, 1, 11, 0, 0, TimeSpan.Zero);
        var document = new PulseOffice.Documents.TextDocument();
        var paragraph = new ParagraphBlock("p1", new TextParagraph("testo"));
        document.Body.Add(paragraph);
        document.Comments.Add(new Comment("c1", "Ada", moment, new BlockContainer([new ParagraphBlock("p2", new TextParagraph("uno"))])));
        paragraph.State = paragraph.State with { Marks = [new CommentMark(0, "c1", MarkEdge.Start), new CommentMark(5, "c1", MarkEdge.End)] };

        using var written = new MemoryStream();
        Assert.True(_docx.Writer(DocxFlavour.Document).Write(document, written).Succeeded);
        written.Position = 0;

        Assert.Equal(moment, Assert.Single(_docx.Reader(DocxFlavour.Document).Read(written).Value!.Comments.All).Date);
    }

    private static void Feed(OpenXmlPart part, string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        part.FeedData(stream);
    }
}
