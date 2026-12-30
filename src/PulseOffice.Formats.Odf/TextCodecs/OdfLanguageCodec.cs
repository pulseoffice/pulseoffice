using System.Xml.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.TextCodecs;

internal enum OdfScript
{
    Western,
    Asian,
    Complex,
}

internal sealed class OdfLanguageCodec(IOdfLanguageAttributes attributes) : OdfXml
{
    public OdfLanguageCodec() : this(new OdfLanguageAttributes())
    {
    }

    public string? Read(XElement? properties, OdfScript script) => attributes.Read(properties, Names(script));

    public TextLanguages Read(XElement? properties) =>
        new(Read(properties, OdfScript.Western), Read(properties, OdfScript.Asian), Read(properties, OdfScript.Complex));

    public IEnumerable<XAttribute> Write(string? tag, OdfScript script) => attributes.Write(tag, Names(script));

    public IEnumerable<XAttribute> Write(TextLanguages languages) =>
        Write(languages.Western, OdfScript.Western)
            .Concat(Write(languages.Asian, OdfScript.Asian))
            .Concat(Write(languages.Complex, OdfScript.Complex));

    private OdfLanguageNames Names(OdfScript script) => script switch
    {
        OdfScript.Asian => OdfLanguageNames.Asian,
        OdfScript.Complex => OdfLanguageNames.Complex,
        _ => OdfLanguageNames.Western,
    };
}
