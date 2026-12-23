using System.Text;
using System.Xml;

namespace PulseOffice.Foundation.Text;

public interface IXmlTextCharacters
{
    bool IsValid(string text);

    bool IsUnpairedSurrogate(string text, int index);

    string Valid(string text);
}

public sealed class XmlTextCharacters : IXmlTextCharacters
{
    public const char Replacement = '\uFFFD';

    public bool IsValid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (IsPair(text, index))
            {
                index++;
                continue;
            }

            if (char.IsSurrogate(character) || !XmlConvert.IsXmlChar(character)) return false;
        }

        return true;
    }

    public bool IsUnpairedSurrogate(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        var character = text[index];
        if (char.IsHighSurrogate(character)) return !IsPair(text, index);
        return char.IsLowSurrogate(character) && (index == 0 || !char.IsHighSurrogate(text[index - 1]));
    }

    public string Valid(string text)
    {
        if (IsValid(text)) return text;

        var builder = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (IsPair(text, index))
            {
                builder.Append(character).Append(text[++index]);
                continue;
            }

            if (char.IsSurrogate(character)) builder.Append(Replacement);
            else if (XmlConvert.IsXmlChar(character)) builder.Append(character);
        }

        return builder.ToString();
    }

    private static bool IsPair(string text, int index) =>
        char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]);
}
