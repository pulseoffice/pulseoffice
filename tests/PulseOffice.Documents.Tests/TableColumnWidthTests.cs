using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class TableColumnWidthTests
{
    [Fact]
    public void Inserting_a_column_keeps_the_table_width()
    {
        var fixture = new Fixture();
        fixture.Editor.InsertTable(fixture.Document, fixture.History, new DocumentPosition(fixture.First.Id, 0), 2, 3);
        var table = fixture.Document.Body.Blocks.OfType<TableBlock>().Single();
        var before = table.Columns.Sum(column => column.Value);
        var cell = table.Rows[0].Cells[1].Content.Blocks.OfType<ParagraphBlock>().Single();
        var editing = new TableEditing(fixture.Stories, fixture.Deletion, fixture.Tree);

        editing.InsertColumn(fixture.Document, fixture.History, editing.Locate(fixture.Document, cell.Id)!, true);
        editing.InsertColumn(fixture.Document, fixture.History, editing.Locate(fixture.Document, cell.Id)!, false);

        Assert.Equal(5, table.Columns.Count);
        Assert.Equal(before, table.Columns.Sum(column => column.Value));
        Assert.All(table.Columns, column => Assert.True(column.Value > 0));
    }
}
