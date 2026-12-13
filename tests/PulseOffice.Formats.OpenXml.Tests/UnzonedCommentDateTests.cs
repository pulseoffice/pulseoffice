using System.IO.Compression;
using System.Text.RegularExpressions;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class UnzonedCommentDateTests
{
    private static readonly DateTime Ten = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTimeOffset LocalTen = new(Ten, TimeZoneInfo.Local.GetUtcOffset(Ten));

    [Theory]
    [InlineData("2026-01-15T10:00:00", true)]
    [InlineData(null, false)]
    public void Docx_comment_dates_without_a_zone_are_local_and_survive_saving(string? foreign, bool rewritten)
    {
        var docx = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new PulseOffice.Documents.TextDocument();
        document.Body.Add(new ParagraphBlock("p", "testo") { Marks = [new CommentMark(0, "c", MarkEdge.Start), new CommentMark(5, "c", MarkEdge.End)] });
        document.Comments.Add(new Comment("c", "Ada", LocalTen, new BlockContainer([new ParagraphBlock("q", "nota")])));
        using var stream = new MemoryStream();
        docx.Writer(DocxFlavour.Document).Write(document, stream);
        if (rewritten) Rewrite(stream, "comments.xml", "w:date=\"[^\"]*\"", $"w:date=\"{foreign}\"");
        stream.Position = 0;

        var read = docx.Reader(DocxFlavour.Document).Read(stream).Value!;

        Assert.Equal(LocalTen, Assert.Single(read.Comments.All).Date);
    }

    [Theory]
    [InlineData("2026-01-15T10:00:00.000", true)]
    [InlineData(null, false)]
    public void Pptx_comment_dates_without_a_zone_are_local_and_survive_saving(string? foreign, bool rewritten)
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var master = masters.CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.AddComment(new SlideComment { Id = "c", Author = "Ada", Text = "nota", CreatedAt = LocalTen });
        deck.AddExisting(slide);
        using var stream = new MemoryStream();
        new PptxWriter().Write(deck, stream);
        if (rewritten) Rewrite(stream, "ppt/comments/", " dt=\"[^\"]*\"", $" dt=\"{foreign}\"");
        stream.Position = 0;

        var read = new PptxReader(themes, masters).Read(stream).Value!;

        Assert.Equal(LocalTen, Assert.Single(read.Slides.Single().Comments).CreatedAt);
    }

    private static void Rewrite(MemoryStream stream, string part, string pattern, string replacement)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true);
        var entry = archive.Entries.Single(entry => entry.FullName.Contains(part, StringComparison.Ordinal) && entry.Name.EndsWith(".xml", StringComparison.Ordinal));
        string content;
        using (var reader = new StreamReader(entry.Open())) content = reader.ReadToEnd();
        var changed = Regex.Replace(content, pattern, replacement);
        Assert.NotEqual(content, changed);
        using var target = entry.Open();
        target.SetLength(0);
        using var writer = new StreamWriter(target);
        writer.Write(changed);
    }
}
