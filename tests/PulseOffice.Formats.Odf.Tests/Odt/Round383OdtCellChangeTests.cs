using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class Round383OdtCellChangeTests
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

        var again = OdtRoundTripTests.RoundTrip(document);

        var row = Assert.IsType<TableBlock>(again.Body[0]).Rows[0];
        Assert.IsType<Deletion>(again.Changes.Find(row.Cells[0].ChangeId!));
        Assert.IsType<Insertion>(again.Changes.Find(row.Cells[1].ChangeId!));
    }
}
