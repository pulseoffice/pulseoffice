using System.Text;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round343DocxWallDatesTests
{
    private const string Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    [Fact]
    public void A_date_without_its_utc_companion_is_read_as_the_wall_time_of_the_zone()
    {
        using var stream = new MemoryStream();
        using var package = WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document);
        var main = package.AddMainDocumentPart();
        using (var xml = new MemoryStream(Encoding.UTF8.GetBytes($"<w:document xmlns:w=\"{Word}\"><w:body><w:p><w:ins w:id=\"1\" w:author=\"a\" w:date=\"2026-12-01T10:00:00Z\"><w:r><w:t>x</w:t></w:r></w:ins></w:p></w:body></w:document>")))
            main.FeedData(xml);

        new DocxUtcDates(TimeZoneInfo.CreateCustomTimeZone("plus1", TimeSpan.FromHours(1), "plus1", "plus1")).Settle(main);

        Assert.Equal("2026-12-01T09:00:00Z", main.Document!.Descendants<DocumentFormat.OpenXml.Wordprocessing.InsertedRun>().Single().Date!.InnerText);
    }
}
