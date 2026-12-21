using System.Security.Cryptography;
using System.Text.Json;

namespace PulseOffice.Exchange;

public sealed class RangeDigests : IRangeDigests
{
    private const int Length = 32;

    public string Of(CellRangeContent grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return Hash(JsonSerializer.SerializeToUtf8Bytes(new { grid.RowCount, grid.ColumnCount, grid.Rows, grid.Merges }));
    }

    public string Of(ExchangeRepresentation picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        return Hash(picture.Data.Span);
    }

    private string Hash(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data))[..Length];
}
