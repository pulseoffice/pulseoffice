using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round383DocxCellChangeTests
{
    [Fact]
    public void Tracked_deleted_and_inserted_cells_survive_the_round_trip()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var date = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        document.Changes.Add(new Deletion("gone", "Ada", date, new BlockContainer()));
        document.Changes.Add(new Insertion("new", "Ada", date));
        var cells = new[] { new TableCell(new BlockContainer([new ParagraphBlock("a", "a")])) { ChangeId = "gone" }, new TableCell(new BlockContainer([new ParagraphBlock("b", "b")])) { ChangeId = "new" } };
        document.Body.Replace([new TableBlock("t", [new TableRow(cells)], [new Twip(1440), new Twip(1440)]), new ParagraphBlock("end", string.Empty)]);
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        using var stream = new MemoryStream();

        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;
        var read = composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        var row = Assert.IsType<TableBlock>(read.Body[0]).Rows[0];
        Assert.IsType<Deletion>(read.Changes.Find(row.Cells[0].ChangeId!));
        Assert.IsType<Insertion>(read.Changes.Find(row.Cells[1].ChangeId!));
    }
}
