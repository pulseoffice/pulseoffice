using System.Buffers;

namespace PulseOffice.Foundation.Text;

public interface ICapitalLigatures
{
    bool Any(string text);

    string? Capitals(char letter);

    string? Initial(string text, int index);
}

public sealed class CapitalLigatures : ICapitalLigatures
{
    private const char ArmenianEv = '\u0587';
    private const char SharpS = '\u00DF';

    private static readonly SearchValues<char> Letters = SearchValues.Create([ArmenianEv, SharpS]);

    public bool Any(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.AsSpan().ContainsAny(Letters);
    }

    public string? Capitals(char letter) => letter switch
    {
        ArmenianEv => "\u0535\u054E",
        SharpS => "SS",
        _ => null,
    };

    public string? Initial(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text[index] == ArmenianEv && (index == 0 || !char.IsLetterOrDigit(text[index - 1])) ? "\u0535\u057E" : null;
    }
}
