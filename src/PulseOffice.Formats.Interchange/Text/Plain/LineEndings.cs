namespace PulseOffice.Formats.Interchange.Text.Plain;

public interface ILineEndings
{
    string? Prevailing(string text, char? quote = null);
}

public sealed class LineEndings : ILineEndings
{
    private const string Windows = "\r\n";
    private const string Unix = "\n";
    private const string ClassicMac = "\r";

    public string? Prevailing(string text, char? quote = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        int windows = 0, unix = 0, classicMac = 0;
        var quoted = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == quote) quoted = !quoted;
            if (quoted) continue;
            if (character == '\n') unix++;
            else if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
            {
                windows++;
                index++;
            }
            else if (character == '\r') classicMac++;
        }

        if (windows + unix + classicMac == 0) return null;
        return windows >= unix && windows >= classicMac ? Windows : unix >= classicMac ? Unix : ClassicMac;
    }
}
