using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Features;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Formats.OpenXml;

public interface IOpenXmlCharacterGuard
{
    void Watch(OpenXmlPackage package);

    void Clean(OpenXmlElement element);
}

public sealed class OpenXmlCharacterGuard(IXmlTextCharacters characters) : IOpenXmlCharacterGuard
{
    private readonly IXmlTextCharacters _characters = characters;

    public void Watch(OpenXmlPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        package.AddPartRootEventsFeature();
        package.Features.GetRequired<IPartRootEventsFeature>().Change += Saving;
    }

    public void Clean(OpenXmlElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        CleanOne(element);
        foreach (var descendant in element.Descendants()) CleanOne(descendant);
    }

    private void Saving(FeatureEventArgs<OpenXmlPart> change)
    {
        if (change.Type == EventType.Saving && change.Argument.RootElement is { } root) Clean(root);
    }

    private void CleanOne(OpenXmlElement element)
    {
        if (element is OpenXmlLeafTextElement leaf && leaf.Text is { } text && !_characters.IsValid(text)) leaf.Text = _characters.Valid(text);
        if (!element.HasAttributes) return;
        foreach (var attribute in element.GetAttributes())
            if (attribute.Value is { } value && !_characters.IsValid(value))
                element.SetAttribute(new OpenXmlAttribute(attribute.Prefix, attribute.LocalName, attribute.NamespaceUri, _characters.Valid(value)));
    }
}
