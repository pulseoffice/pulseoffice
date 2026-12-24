using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round415OdsThreadTests
{
    private static readonly XNamespace Loext = "urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0";

    private static byte[] Reference => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Calc", "reference-threaded-comments.ods"));

    private static CellAddress A(string text) => CellAddress.TryParseA1(text, out var address) ? address : throw new ArgumentException(text);

    private static byte[] Write(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        return stream.ToArray();
    }

    private static Workbook Read(byte[] bytes) => new OdsReader().Read(new MemoryStream(bytes)).Value!;

    private static XDocument Content(byte[] bytes)
    {
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        using var content = archive.GetEntry("content.xml")!.Open();
        return XDocument.Load(content);
    }

    private static byte[] Change(byte[] bytes, Func<string, string> change)
    {
        using var output = new MemoryStream();
        output.Write(bytes);
        using (var archive = new ZipArchive(output, ZipArchiveMode.Update, true))
        {
            var entry = archive.GetEntry("content.xml")!;
            string text;
            using (var reader = new StreamReader(entry.Open())) text = reader.ReadToEnd();
            entry.Delete();
            using var writer = new StreamWriter(archive.CreateEntry("content.xml").Open());
            writer.Write(change(text));
        }
        return output.ToArray();
    }

    private static void HoldsTheReferenceThreads(Worksheet sheet)
    {
        var first = sheet.Comments[A("A1")];
        Assert.Equal(("Root one", "Ada Root", CommentKind.Thread, true), (first.Text, first.Author, first.Kind, first.IsResolved));
        Assert.Equal(new DateTimeOffset(2026, 3, 4, 10, 20, 30, TimeSpan.Zero), first.CreatedAt);
        Assert.Equal("{11111111-1111-4111-8111-111111111111}", first.Id);
        Assert.Equal(new CommentPerson("{AAAAAAAA-1111-4111-8111-111111111111}", "Ada Root", "ada", "None"), first.Account);
        var reply = Assert.Single(first.Replies);
        Assert.Equal(("Reply two", "Bob Reply"), (reply.Text, reply.Author));
        Assert.Equal(new DateTimeOffset(2026, 3, 5, 11, 0, 0, TimeSpan.Zero), reply.CreatedAt);

        var second = sheet.Comments[A("A2")];
        Assert.Equal(("Solo", "Bob Reply", CommentKind.Thread, false), (second.Text, second.Author, second.Kind, second.IsResolved));

        var note = sheet.Comments[A("A3")];
        Assert.Equal(("Plain note", "Nota Autore", CommentKind.Note), (note.Text, note.Author, note.Kind));
        Assert.Null(note.CreatedAt);
    }

    [Fact]
    public void Threads_of_the_reference_file_are_read_whole() => HoldsTheReferenceThreads(Read(Reference).Sheets[0]);

    [Fact]
    public void They_come_back_the_same_after_our_own_save() => HoldsTheReferenceThreads(Read(Write(Read(Reference))).Sheets[0]);

    [Fact]
    public void We_write_the_same_thread_elements_as_the_reference_file()
    {
        var expected = Content(Reference);
        var written = Content(Write(Read(Reference)));

        foreach (var name in new[] { "threaded-comment", "persons" })
            Assert.Equal(
                expected.Descendants(Loext + name).Select(Shape),
                written.Descendants(Loext + name).Select(Shape));
        Assert.Empty(written.Descendants(Loext + "text").Elements());
    }

    private static string Shape(XElement element) =>
        element.Name.LocalName + "[" + string.Join(' ', element.Attributes().Where(attribute => attribute.Name.Namespace == Loext).OrderBy(attribute => attribute.Name.LocalName, StringComparer.Ordinal).Select(attribute => attribute.Name.LocalName + "=" + attribute.Value)) + "]"
        + string.Concat(element.Nodes().Select(node => node is XElement child ? Shape(child) : ((XText)node).Value));

    [Fact]
    public void A_thread_whose_texts_are_empty_shows_its_fallback_text()
    {
        var bytes = Change(Reference, content => Regex.Replace(content, "<loext:text>.*?</loext:text>", "<loext:text/>"));

        var comment = Read(bytes).Sheets[0].Comments[A("A2")];

        Assert.Contains("Solo", comment.Text, StringComparison.Ordinal);
        Assert.Equal(CommentKind.Thread, comment.Kind);
    }

    [Fact]
    public void Copied_threads_and_people_of_one_name_keep_distinct_identities()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var thread = new CellComment
        {
            Text = "One\n  two",
            Id = "{11111111-1111-4111-8111-111111111111}",
            Author = "Ada",
            Account = new CommentPerson("{AAAAAAAA-1111-4111-8111-111111111111}", "Ada", "S::ada@one.example", "AD"),
            Replies = [new CommentReply { Text = "Yes", Author = "Ada", Account = new CommentPerson("{BBBBBBBB-1111-4111-8111-111111111111}", "Ada", "S::ada@two.example", "AD") }],
        };
        sheet.Comments[A("A1")] = thread;
        sheet.Comments[A("B1")] = thread;

        var bytes = Write(workbook);
        var read = Read(bytes).Sheets[0].Comments;

        Assert.Equal(4, Content(bytes).Descendants().Attributes(Loext + "id").Select(id => id.Value).Distinct().Count());
        Assert.Equal(thread.Account, read[A("B1")].Account);
        Assert.Equal(thread.Replies[0].Account, read[A("B1")].Replies[0].Account);
        Assert.Equal("One\n  two", read[A("A1")].Text);
    }

    [Fact]
    public void The_visible_reply_header_shows_local_time()
    {
        var workbook = Workbook.CreateDefault();
        var moment = new DateTimeOffset(2026, 3, 5, 11, 0, 0, TimeSpan.FromHours(-7));
        workbook.Sheets[0].Comments[A("A1")] = new CellComment { Text = "Q", Replies = [new CommentReply { Text = "R", Author = "Bob", CreatedAt = moment }] };

        var texts = Content(Write(workbook)).Descendants(XName.Get("p", "urn:oasis:names:tc:opendocument:xmlns:text:1.0")).Select(paragraph => paragraph.Value);

        Assert.Contains($"Bob, {moment.ToLocalTime():yyyy-MM-dd HH:mm}:", texts);
    }
}
