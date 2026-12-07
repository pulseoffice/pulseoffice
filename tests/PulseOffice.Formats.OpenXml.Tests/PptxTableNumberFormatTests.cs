using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxTableNumberFormatTests
{
    [Fact]
    public void A_formatted_number_comes_back_as_the_same_number_format_and_text()
    {
        var number = new TableCellNumber(0, 0, 1234.5, "#,##0.00 \"€\"", "1.234,50 €");
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("Amount", DataValueKind.Number)], Rows = [[1234.5], [7.0]] },
            Style = new DataTableStyle { HeaderRow = true },
            CellNumbers = [number],
        };
        var element = new ObjectElement { Id = "t", Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(4000), new Twip(1000)), Content = table };
        var mapper = new PptxDeckTableMapper();

        var built = mapper.Build(element, table, 2);
        var read = (DataTableObject)mapper.Read(built, "t")!.Content;

        Assert.Contains("1.234,50 €", built.InnerText, StringComparison.Ordinal);
        Assert.Equal(DataValueKind.Number, read.Snapshot.Columns[0].Kind);
        Assert.Equal([1234.5, 7.0], read.Snapshot.Rows.Select(row => row[0]));
        Assert.Equal([number], read.CellNumbers);
    }
}
