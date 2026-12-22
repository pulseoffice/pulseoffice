using System.Globalization;

namespace PulseOffice.Data;

public interface IDataValueText
{
    string Of(object value);
}

public sealed class DataValueText : IDataValueText
{
    public const int ShownBytes = 32;

    public string Of(object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value switch
        {
            byte[] bytes => Hex(bytes),
            ReadOnlyMemory<byte> memory => Hex(memory.ToArray()),
            Guid id => id.ToString("D", CultureInfo.InvariantCulture),
            char letter => letter.ToString(),
            _ => value.ToString() ?? string.Empty,
        };
    }

    private static string Hex(byte[] bytes) =>
        "0x" + Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, ShownBytes)) + (bytes.Length > ShownBytes ? "…" : string.Empty);
}
