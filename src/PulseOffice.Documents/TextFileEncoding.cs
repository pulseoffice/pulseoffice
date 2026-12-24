namespace PulseOffice.Documents;

public sealed record TextFileEncoding(System.Text.Encoding Encoding, bool Preamble)
{
    public string? LineEnding { get; init; }
}
