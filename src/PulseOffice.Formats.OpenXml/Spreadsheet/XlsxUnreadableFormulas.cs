using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;
using ModelCell = PulseOffice.Sheets.Cell;
using XlsxCell = DocumentFormat.OpenXml.Spreadsheet.Cell;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxUnreadableFormulas(IFormulaReadability readability, OoxmlTextEscape escape)
{
    private const string ExtensionUri = "{2B7C9E14-6D3A-4F58-9A0E-C1D5B8437F62}";
    private const string Namespace = "urn:pulseoffice:spreadsheet:cell";
    private const string Prefix = "psc";
    private const string Element = "formula";
    private const string Text = "text";

    public XlsxUnreadableFormulas()
        : this(new FormulaReadability(), new OoxmlTextEscape())
    {
    }

    public bool Holds(ModelCell cell) =>
        cell is { HasFormula: true, IsForeignFormula: false } && cell.Value.Kind is ValueKind.Empty or ValueKind.Error && !readability.Reads(cell.Formula!);

    public bool Misreads(string formula) => !readability.Reads(formula);

    public int CountIn(PulseOffice.Sheets.Workbook workbook) =>
        workbook.Sheets.Sum(sheet => sheet.NonEmptyCells().Count(entry => Holds(entry.Value)));

    public void Write(XlsxCell cell, string formula)
    {
        cell.CellFormula = null;
        cell.CellValue = new DocumentFormat.OpenXml.Spreadsheet.CellValue("#NAME?");
        cell.DataType = CellValues.Error;
        var kept = new OpenXmlUnknownElement(Prefix, Element, Namespace);
        kept.SetAttribute(new OpenXmlAttribute(Text, string.Empty, escape.Encode(formula)));
        cell.Append(new ExtensionList(new Extension(kept) { Uri = ExtensionUri }));
    }

    public string? Read(XlsxCell cell) =>
        cell.GetFirstChild<ExtensionList>()?.Elements<Extension>()
            .Where(extension => extension.Uri?.Value == ExtensionUri)
            .SelectMany(extension => extension.ChildElements)
            .Where(element => element.NamespaceUri == Namespace && element.LocalName == Element)
            .SelectMany(element => element.GetAttributes())
            .Where(attribute => attribute.LocalName == Text && attribute.Value is { Length: > 1 })
            .Select(attribute => escape.Decode(attribute.Value!))
            .FirstOrDefault();
}
