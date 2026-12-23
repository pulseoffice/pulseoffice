using System.Xml.Linq;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Formats.Packaging;

public sealed class XmlCharacterFilter(IXmlTextCharacters? characters = null)
{
    private readonly IXmlTextCharacters _characters = characters ?? new XmlTextCharacters();

    public void Clean(XContainer document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document is XElement self)
            foreach (var attribute in self.Attributes().Where(attribute => !_characters.IsValid(attribute.Value)))
                attribute.Value = Valid(attribute.Value);
        foreach (var node in document.DescendantNodes())
        {
            switch (node)
            {
                case XText text when !_characters.IsValid(text.Value):
                    text.Value = Valid(text.Value);
                    break;
                case XElement element:
                    foreach (var attribute in element.Attributes().Where(attribute => !_characters.IsValid(attribute.Value)))
                        attribute.Value = Valid(attribute.Value);
                    break;
            }
        }
    }

    public string Valid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _characters.Valid(text);
    }
}
