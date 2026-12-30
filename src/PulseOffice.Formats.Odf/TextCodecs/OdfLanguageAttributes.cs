using System.Xml.Linq;
using PulseOffice.Formats.Packaging;

namespace PulseOffice.Formats.Odf.TextCodecs;

internal sealed record OdfLanguageNames(XName Language, XName Script, XName Country, XName WholeTag)
{
    public static OdfLanguageNames Western { get; } = new(
        OdfPackage.Namespaces.Fo + "language", OdfPackage.Namespaces.Fo + "script", OdfPackage.Namespaces.Fo + "country", OdfPackage.Namespaces.Style + "rfc-language-tag");

    public static OdfLanguageNames Asian { get; } = Of(OdfPackage.Namespaces.Style, "-asian");

    public static OdfLanguageNames Complex { get; } = Of(OdfPackage.Namespaces.Style, "-complex");

    public static OdfLanguageNames Number { get; } = Of(OdfPackage.Namespaces.Number, string.Empty);

    private static OdfLanguageNames Of(XNamespace space, string suffix) =>
        new(space + ("language" + suffix), space + ("script" + suffix), space + ("country" + suffix), space + ("rfc-language-tag" + suffix));
}

internal interface IOdfLanguageAttributes
{
    IEnumerable<XAttribute> Write(string? tag, OdfLanguageNames names, bool statesNoCountry = true);

    string? Read(XElement? properties, OdfLanguageNames names);
}

internal sealed class OdfLanguageAttributes : IOdfLanguageAttributes
{
    private const string None = "none";

    public IEnumerable<XAttribute> Write(string? tag, OdfLanguageNames names, bool statesNoCountry = true)
    {
        var parts = (tag ?? string.Empty).Trim().Replace('_', '-').Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) yield break;
        var next = 1;
        var script = next < parts.Length && IsScript(parts[next]) ? parts[next++] : null;
        var country = next < parts.Length && IsCountry(parts[next]) ? parts[next++] : null;
        yield return new XAttribute(names.Language, parts[0].ToLowerInvariant());
        if (script is not null) yield return new XAttribute(names.Script, char.ToUpperInvariant(script[0]) + script[1..].ToLowerInvariant());
        if (country is not null) yield return new XAttribute(names.Country, country.ToUpperInvariant());
        else if (statesNoCountry) yield return new XAttribute(names.Country, None);
        if (next < parts.Length) yield return new XAttribute(names.WholeTag, string.Join('-', parts));
    }

    public string? Read(XElement? properties, OdfLanguageNames names)
    {
        if (properties is null) return null;
        if (Value(properties, names.WholeTag) is { } whole) return whole;
        if (Value(properties, names.Language) is not { } language) return null;
        return string.Join('-', new[] { language, Value(properties, names.Script), Value(properties, names.Country) }.OfType<string>());
    }

    private static string? Value(XElement properties, XName name) =>
        (string?)properties.Attribute(name) is { Length: > 0 } value && value != None ? value : null;

    private static bool IsScript(string subtag) => subtag.Length == 4 && subtag.All(char.IsAsciiLetter);

    private static bool IsCountry(string subtag) =>
        subtag.Length == 2 && subtag.All(char.IsAsciiLetter) || subtag.Length == 3 && subtag.All(char.IsAsciiDigit);
}
