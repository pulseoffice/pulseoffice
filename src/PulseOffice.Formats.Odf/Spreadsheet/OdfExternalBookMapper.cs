using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfExternalBookMapper
{
    private static readonly XNamespace Ours = "urn:pulseoffice:spreadsheet";
    private readonly OdfBookUris _uris = new();

    public XElement? Build(Workbook workbook)
    {
        if (workbook.ExternalBooks.Count == 0) return null;
        return new XElement(Ours + "external-books", workbook.ExternalBooks.All.Select(book =>
            new XElement(Ours + "external-book", new XAttribute(Ours + "target", _uris.Of(book.Target)),
                book.Sheets.Select(sheet => new XElement(Ours + "external-sheet", new XAttribute(Ours + "name", sheet.Name),
                    sheet.Cells.OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column).Select(pair => Cell(pair.Key, pair.Value)))))));
    }

    public void Read(XDocument content, Workbook workbook)
    {
        foreach (var book in content.Descendants(Ours + "external-book"))
        {
            if ((string?)book.Attribute(Ours + "target") is not { Length: > 0 } target) continue;
            var model = workbook.ExternalBooks.Book(target);
            foreach (var sheet in book.Elements(Ours + "external-sheet"))
            {
                var cached = model.Sheet((string?)sheet.Attribute(Ours + "name") ?? string.Empty);
                foreach (var cell in sheet.Elements(Ours + "cell"))
                    if (CellAddress.TryParseA1((string?)cell.Attribute(Ours + "address") ?? string.Empty, out var address))
                        cached.Cells[address] = Value(cell);
            }
        }
    }

    private XElement Cell(CellAddress address, CellValue value) => new(Ours + "cell",
        new XAttribute(Ours + "address", address.ToA1()),
        new XAttribute(Ours + "type", value.Kind.ToString()),
        new XAttribute(Ours + "value", value.Kind switch
        {
            ValueKind.Number => value.AsNumber().ToString("R", CultureInfo.InvariantCulture),
            ValueKind.Boolean => value.AsBoolean() ? "true" : "false",
            ValueKind.Error => ((int)value.Error).ToString(CultureInfo.InvariantCulture),
            _ => value.ToString(),
        }));

    private CellValue Value(XElement cell)
    {
        var text = (string?)cell.Attribute(Ours + "value") ?? string.Empty;
        return (string?)cell.Attribute(Ours + "type") switch
        {
            nameof(ValueKind.Number) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? CellValue.Number(number) : CellValue.Empty,
            nameof(ValueKind.Boolean) => CellValue.Boolean(text == "true"),
            nameof(ValueKind.Error) => int.TryParse(text, CultureInfo.InvariantCulture, out var error) ? CellValue.FromError((CellError)error) : CellValue.Empty,
            nameof(ValueKind.Text) => CellValue.Text(text),
            _ => CellValue.Empty,
        };
    }
}
