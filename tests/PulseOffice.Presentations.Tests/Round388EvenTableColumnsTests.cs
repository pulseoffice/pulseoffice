using PulseOffice.Document.Embedding;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round388EvenTableColumnsTests
{
    [Fact]
    public void Even_columns_stay_equal_whatever_the_text()
    {
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot
            {
                Columns = [new DataColumn("Alpha beta gamma delta epsilon", DataValueKind.Text), new DataColumn(string.Empty, DataValueKind.Text), new DataColumn(string.Empty, DataValueKind.Text)],
                Rows = [],
            },
            Layout = TableLayout.EvenColumns(3),
        };

        Assert.All(new TableGeometry().ColumnShares(table), share => Assert.Equal(1.0 / 3, share, 9));
    }
}
