using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxCellExtension
{
    private const string ExtensionUri = "{8D3F2B61-4C7A-4E95-B1D8-6A0E9F27C5B4}";
    private const string Namespace = "urn:pulseoffice:spreadsheet:cell";
    private const string Prefix = "psc";

    public void Write(PulseOffice.Sheets.Styling.CellStyle style, CellFormat format)
    {
        if (!style.HideWhenPrinting && style.Asian == CellAsianLayout.Default) return;

        var cell = new OpenXmlUnknownElement(Prefix, "cell", Namespace);
        if (style.HideWhenPrinting) cell.SetAttribute(new OpenXmlAttribute("print-content", string.Empty, "0"));
        if (!style.Asian.HangingPunctuation) cell.SetAttribute(new OpenXmlAttribute("hanging-punctuation", string.Empty, "0"));
        if (!style.Asian.ForbiddenRules) cell.SetAttribute(new OpenXmlAttribute("forbidden-rules", string.Empty, "0"));
        if (!style.Asian.AsianSpacing) cell.SetAttribute(new OpenXmlAttribute("asian-spacing", string.Empty, "0"));
        format.Append(new ExtensionList(new Extension(cell) { Uri = ExtensionUri }));
    }

    public PulseOffice.Sheets.Styling.CellStyle Read(CellFormat format, PulseOffice.Sheets.Styling.CellStyle style)
    {
        var cell = format.GetFirstChild<ExtensionList>()?.Elements<Extension>()
            .Where(extension => extension.Uri?.Value == ExtensionUri)
            .SelectMany(extension => extension.ChildElements)
            .FirstOrDefault(element => element.NamespaceUri == Namespace && element.LocalName == "cell");
        if (cell is null) return style;

        bool Off(string name) => cell.GetAttributes().Any(attribute => attribute.LocalName == name && attribute.Value is "0" or "false");

        return style with
        {
            HideWhenPrinting = Off("print-content"),
            Asian = new CellAsianLayout(!Off("hanging-punctuation"), !Off("forbidden-rules"), !Off("asian-spacing")),
        };
    }
}
