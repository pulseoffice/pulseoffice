using PulseOffice.Data;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Queries.Tests;

public sealed class Round345BinaryValueTests
{
    [Fact]
    public void A_binary_column_imports_as_hexadecimal_text()
    {
        Assert.Equal(CellValue.Text("0x0001"), new QueryValueConverter().Convert(new byte[] { 0, 1 }));
    }

    [Fact]
    public void A_long_binary_value_is_cut_short()
    {
        Assert.EndsWith("…", new DataValueText().Of(new byte[100]), StringComparison.Ordinal);
    }
}
