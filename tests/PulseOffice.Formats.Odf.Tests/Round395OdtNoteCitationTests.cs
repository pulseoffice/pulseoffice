using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round395OdtNoteCitationTests
{
    private static readonly XNamespace TextNs = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    private static Note Note(string id, NoteKind kind) => new(id, kind, new BlockContainer([new ParagraphBlock(id + "p", "nota")]));

    [Fact]
    public void Citations_follow_each_note_class_with_its_format_and_restart()
    {
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace(
        [
            new ParagraphBlock("p1", "uno due") { Marks = [new NoteMark(1, "f1"), new NoteMark(3, "f2"), new NoteMark(5, "e1")] },
            new ParagraphBlock("p2", new TextParagraph("tre") { PageStyleName = DefaultStyleNames.Standard }) { Marks = [new NoteMark(1, "f3")] },
        ]);
        foreach (var note in new[] { Note("f1", NoteKind.Footnote), Note("f2", NoteKind.Footnote), Note("e1", NoteKind.Endnote), Note("f3", NoteKind.Footnote) })
            document.Notes.Add(note);
        document.Notes.FootnoteSettings = document.Notes.FootnoteSettings with { FormatName = "a", Restart = NoteNumbering.Section };
        document.Notes.EndnoteSettings = document.Notes.EndnoteSettings with { FormatName = "I" };
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var content = zip.GetEntry("content.xml")!.Open();

        var citations = XDocument.Load(content).Descendants(TextNs + "note-citation").Select(element => element.Value);

        Assert.Equal(["a", "b", "I", "a"], citations);
    }
}
