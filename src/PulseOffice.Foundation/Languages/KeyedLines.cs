namespace PulseOffice.Foundation.Languages;

public interface IKeyedLines
{
    IEnumerable<KeyValuePair<string, string>> Read(Stream stream);
}

public sealed class KeyedLines : IKeyedLines
{
    public IEnumerable<KeyValuePair<string, string>> Read(Stream stream)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        while (reader.ReadLine() is { } line)
        {
            var bar = line.IndexOf('|', StringComparison.Ordinal);
            if (bar > 0 && line[(bar + 1)..].Trim() is { Length: > 0 } value) yield return KeyValuePair.Create(line[..bar].Trim(), value);
        }
    }
}
