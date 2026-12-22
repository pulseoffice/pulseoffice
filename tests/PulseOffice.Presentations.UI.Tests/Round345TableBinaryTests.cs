using System.Globalization;
using PulseOffice.Data.UI;
using PulseOffice.Document.Embedding;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round345TableBinaryTests
{
    [Fact]
    public void A_binary_value_in_a_data_table_shows_as_hexadecimal()
    {
        Assert.Equal("0x0001", new TableCellDrafts().Shown(new byte[] { 0, 1 }, DataValueKind.Text, CultureInfo.InvariantCulture));
    }
}
