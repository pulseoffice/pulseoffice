using System.Globalization;
using PulseOffice.Data.UI;
using PulseOffice.Document.Embedding;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class QueueTableNumberTextTests
{
    [Fact]
    public void An_edited_number_is_drawn_with_the_cell_number_format()
    {
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = "", Sql = "" },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("Amount", DataValueKind.Number)], Rows = [[2500.0]] },
            CellNumbers = [new TableCellNumber(0, 0, 1234.5, "#,##0.00", "1,234.50")],
            Style = new DataTableStyle { HeaderRow = false },
        };

        var cell = new TableCellDrafts().Of(table, CultureInfo.InvariantCulture).Single();

        Assert.Equal("2,500.00", cell.Text.PlainText);
    }
}
