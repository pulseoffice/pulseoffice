using System.Xml;
using System.Xml.Linq;
using DocumentFormat.OpenXml.CustomXmlDataProperties;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Forms;
using PulseOffice.Security;

namespace PulseOffice.Formats.OpenXml;

public sealed class OoxmlMacroPart
{
    private readonly XNamespace _macros = "urn:pulseoffice:macros";
    private readonly MacroSignatureXml _signatures = new();

    public void Write(OpenXmlPart main, IMacroLibrary macros, MacroSignature? signature)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(macros);
        if (macros.All.Count == 0) return;

        var document = new XDocument(new XElement(_macros + "macros",
            macros.All.Select(macro => new XElement(_macros + "macro",
                new XAttribute("name", macro.Name),
                new XAttribute("language", macro.Language.ToString()),
                new XCData(macro.Source))),
            signature is null ? null : _signatures.Element(_macros + "signature", signature)));

        var part = main switch
        {
            WorkbookPart workbook => workbook.AddNewPart<CustomXmlPart>("application/xml", null),
            MainDocumentPart text => text.AddNewPart<CustomXmlPart>("application/xml", null),
            PresentationPart deck => deck.AddNewPart<CustomXmlPart>("application/xml", null),
            _ => throw new ArgumentException("Macros are kept only beside a workbook, document or presentation part.", nameof(main)),
        };
        using (var stream = part.GetStream(FileMode.Create, FileAccess.Write)) document.Save(stream);
        part.AddNewPart<CustomXmlPropertiesPart>().DataStoreItem = new DataStoreItem(new SchemaReferences(new SchemaReference { Uri = _macros.NamespaceName }))
        {
            ItemId = "{" + Guid.NewGuid().ToString().ToUpperInvariant() + "}",
        };
    }

    public MacroSignature? Read(OpenXmlPart main, IMacroLibrary macros)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(macros);

        foreach (var part in main.GetPartsOfType<CustomXmlPart>())
        {
            if (Load(part) is not { } root) continue;
            foreach (var element in root.Elements(_macros + "macro"))
            {
                if ((string?)element.Attribute("name") is not { Length: > 0 } name) continue;
                var language = (string?)element.Attribute("language") == nameof(MacroLanguage.Python) ? MacroLanguage.Python : MacroLanguage.JavaScript;
                macros.Store(new DocumentMacro(name, language, element.Value));
            }
            return root.Element(_macros + "signature") is { } signed ? _signatures.From(signed) : null;
        }
        return null;
    }

    private XElement? Load(OpenXmlPart part)
    {
        try
        {
            using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            return reader.MoveToContent() == XmlNodeType.Element && reader.LocalName == "macros" && reader.NamespaceURI == _macros.NamespaceName
                ? (XElement)XNode.ReadFrom(reader)
                : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
