using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round360DeckTableTests
{
    [Fact]
    public void The_default_style_rules_off_its_header_row()
    {
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot { Columns = [new DataColumn(string.Empty, DataValueKind.Text)], Rows = [[string.Empty]] },
        };

        var styled = new DeckTableLooks().Apply(table, new TableStylePresets().Find("default")!, headerRow: true, new TableBanding());

        var header = styled.CellFormats.Single(format => format.Row == TableCellFormat.HeaderRow).Look!;
        var body = styled.CellFormats.Single(format => format.Row == 0).Look!;
        Assert.True(header.Bottom!.WidthPoints > body.Bottom!.WidthPoints);
    }
}
