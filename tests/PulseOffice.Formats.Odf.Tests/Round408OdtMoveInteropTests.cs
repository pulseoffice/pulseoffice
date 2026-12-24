using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.Packaging;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round408OdtMoveInteropTests
{
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    private static readonly XNamespace Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private static readonly XNamespace Loext = OdfPackage.Namespaces.Loext;

    private static TextDocument Moved()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Changes.Add(new Deletion("from", "Ada", DateTimeOffset.UnixEpoch, new BlockContainer([new ParagraphBlock("r1", new TextParagraph("moved") { Runs = [new TextRun("moved")] })])) { MoveId = "m1" });
        document.Changes.Add(new Insertion("to", "Ada", DateTimeOffset.UnixEpoch) { MoveId = "m1" });
        document.Changes.Add(new ParagraphFormatChange("centred", "Bruno", DateTimeOffset.UnixEpoch, new TextParagraph(string.Empty)) { PreviousKnown = false });
        document.Body.Replace(
        [
            new ParagraphBlock("p1", new TextParagraph("stays") { Runs = [new TextRun("stays")] }) { Marks = [new ChangeMark(0, "from", MarkEdge.Point), new ChangeMark(0, "centred", MarkEdge.Point)] },
            new ParagraphBlock("p2", new TextParagraph("end moved") { Runs = [new TextRun("end moved")] }) { Marks = [new ChangeMark(4, "to", MarkEdge.Start), new ChangeMark(9, "to", MarkEdge.End)] },
        ]);
        return document;
    }

    private static MemoryStream Rewritten(Action<XDocument> change)
    {
        using var written = new MemoryStream();
        Assert.True(new OdtWriter().Write(Moved(), written).Succeeded);
        var result = new MemoryStream();
        written.Position = 0;
        written.CopyTo(result);
        using (var archive = new ZipArchive(result, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = archive.GetEntry("content.xml")!;
            XDocument content;
            using (var input = entry.Open()) content = XDocument.Load(input);
            change(content);
            entry.Delete();
            using var output = archive.CreateEntry("content.xml").Open();
            content.Save(output);
        }
        result.Position = 0;
        return result;
    }

    [Fact]
    public void Moves_are_written_with_the_shared_move_number_inside_the_change_info()
    {
        XDocument? seen = null;
        using var _ = Rewritten(content => seen = new XDocument(content));

        var numbers = seen!.Descendants(Office + "change-info").Select(info => (string?)info.Element(Loext + "move-id")).OfType<string>().ToList();
        Assert.Equal(2, numbers.Count);
        Assert.Single(numbers.Distinct());
    }

    [Fact]
    public void Moves_and_unknown_changes_written_by_another_suite_are_read()
    {
        using var stream = Rewritten(content =>
        {
            foreach (var attribute in content.Descendants().Attributes().Where(attribute => attribute.Name.LocalName is "move-id" or "kind").ToList()) attribute.Remove();
            foreach (var element in content.Descendants(Text + "format-change").ToList()) element.Name = Text + "UnknownChange";
        });

        var read = new OdtReader().Read(stream).Value!;

        var from = read.Changes.All.OfType<Deletion>().Single().MoveId;
        Assert.NotNull(from);
        Assert.Equal(from, read.Changes.All.OfType<Insertion>().Single().MoveId);
        Assert.Equal("Bruno", read.Changes.All.OfType<ParagraphFormatChange>().Single().Author);
    }
}
