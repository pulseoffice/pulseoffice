using PulseOffice.Document.Embedding;
using PulseOffice.Exchange.Description;
using Xunit;

namespace PulseOffice.Exchange.Tests;

public sealed class DeckTableDescriptionTests
{
    [Fact]
    public void A_table_with_a_header_row_is_described_with_that_row_first()
    {
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("Head", DataValueKind.Text), new DataColumn("Other", DataValueKind.Text)], Rows = [["a", "b"], ["c", "d"]] },
            Style = new DataTableStyle { HeaderRow = true },
        };

        var description = new ContentDescriber().Object(table);

        Assert.Equal(3, description["rows"]);
        var cells = Assert.IsType<List<List<string>>>(description["cells"]);
        Assert.Equal("Head", cells[0][0]);
        Assert.Equal("c", cells[2][0]);
    }
}
