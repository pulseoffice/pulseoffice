using System.IO.Compression;
using System.Text.RegularExpressions;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class UnzonedCommentDateTests
{
    private static readonly DateTime Ten = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTimeOffset LocalTen = new(Ten, TimeZoneInfo.Local.GetUtcOffset(Ten));

    private readonly RecordedMoments _tokyo = new(TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(9), "t", "t"));

    [Theory]
    [InlineData("2026-01-15T10:00:00", 1)]
    [InlineData("2026-01-15T10:00:00.123456789", 1)]
    [InlineData("2026-01-15T10:00:00Z", 10)]
    [InlineData("2026-01-15T10:00:00+01:00", 9)]
    [InlineData("2026-01-15T10:00:00.123456789-05:00", 15)]
    public void Only_a_date_without_a_zone_is_local(string text, int utcHour) =>
        Assert.Equal(utcHour, _tokyo.Read(text)!.Value.UtcDateTime.Hour);

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("yesterday")]
    public void What_is_not_a_date_gives_nothing(string? text) => Assert.Null(_tokyo.Read(text));

    [Fact]
    public void The_first_instant_does_not_overflow() => Assert.NotNull(_tokyo.Read("0001-01-01T00:00:00"));

    [Fact]
    public void A_written_moment_reads_back_in_any_zone() =>
        Assert.Equal(LocalTen, _tokyo.Read(_tokyo.Write(LocalTen)));

    [Fact]
    public void Odt_comment_dates_without_a_zone_are_local_and_survive_saving()
    {
        var document = new TextDocument();
        document.Body.Add(new ParagraphBlock("p", "testo") { Marks = [new CommentMark(0, "c", MarkEdge.Point)] });
        document.Comments.Add(new Comment("c", "Ada", LocalTen, new BlockContainer([new ParagraphBlock("q", "nota")])));

        var read = new OdtReader().Read(Unzoned(stream => new OdtWriter().Write(document, stream))).Value!;
        Assert.Equal(LocalTen, Assert.Single(read.Comments.All).Date);

        using var again = new MemoryStream();
        new OdtWriter().Write(read, again);
        again.Position = 0;
        Assert.Equal(LocalTen, Assert.Single(new OdtReader().Read(again).Value!.Comments.All).Date);
    }

    [Fact]
    public void Ods_comment_dates_without_a_zone_are_local()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Comments[new CellAddress(0, 0)] = new CellComment { Text = "nota", Author = "Ada", CreatedAt = LocalTen };

        var read = new OdsReader().Read(Unzoned(stream => new OdsWriter().Write(workbook, stream))).Value!;

        Assert.Equal(LocalTen, read.Sheets[0].Comments[new CellAddress(0, 0)].CreatedAt);
    }

    [Fact]
    public void Odp_comment_dates_without_a_zone_are_local()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var master = masters.CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.AddComment(new SlideComment { Id = "c", Author = "Ada", Text = "nota", CreatedAt = LocalTen });
        deck.AddExisting(slide);

        var read = new OdpReader(themes, masters).Read(Unzoned(stream => new OdpWriter().Write(deck, stream))).Value!;

        Assert.Equal(LocalTen, Assert.Single(read.Slides.Single().Comments).CreatedAt);
    }

    private static MemoryStream Unzoned(Action<MemoryStream> write)
    {
        var stream = new MemoryStream();
        write(stream);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("content.xml")!;
            string content;
            using (var reader = new StreamReader(entry.Open())) content = reader.ReadToEnd();
            var local = Regex.Replace(content, "<dc:date>[^<]*</dc:date>", "<dc:date>2026-01-15T10:00:00</dc:date>");
            Assert.Contains("<dc:date>", content, StringComparison.Ordinal);
            using var target = entry.Open();
            target.SetLength(0);
            using var writer = new StreamWriter(target);
            writer.Write(local);
        }

        stream.Position = 0;
        return stream;
    }
}
