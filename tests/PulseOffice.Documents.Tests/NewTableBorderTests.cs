using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Editing.Tables;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class NewTableBorderTests
{
    private readonly Fixture _f = new();

    [Fact]
    public void Inserted_and_converted_tables_have_bordered_cells()
    {
        _f.Type("a;b");
        var conversion = new TableConversion(_f.Stories, _f.Text, new TableCellFactory(), _f.Deletion, new TableSpanCutting());
        conversion.ToTable(_f.Document, _f.History, DocumentRange.In(_f.First.Id, 0, 0), new TextTableOptions(TableTextSeparator.Semicolon), 400);
        var converted = (TableBlock)_f.Document.Body[0];
        var other = new Fixture();
        other.Editor.InsertTable(other.Document, other.History, new DocumentPosition(other.First.Id, 0), 2, 2);
        var inserted = other.Document.Body.Blocks.OfType<TableBlock>().Single();

        Assert.NotSame(converted, inserted);
        Assert.All(new[] { converted, inserted }.SelectMany(table => table.Rows).SelectMany(row => row.Cells),
            cell => Assert.Equal(DefaultStyleNames.NewTableCellBorders, cell.Borders));
    }
}
