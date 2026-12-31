using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfExternalBookMapper
{
    private const string CopyResultsOnly = "copy-results-only";
    private static readonly XNamespace Ours = "urn:pulseoffice:spreadsheet";
    private static readonly XNamespace Xlink = Namespaces.Xlink;
    private readonly OdfBookUris _uris = new();
    private readonly OdfFormulaSyntax _formulas = new();

    public IEnumerable<XElement> BuildTables(Workbook workbook, OdfTableStyleMapper styles)
    {
        foreach (var book in workbook.ExternalBooks.All)
        {
            var iri = _uris.Of(book.Target);
            foreach (var sheet in book.Sheets)
            {
                var table = new XElement(Namespaces.Table + "table",
                    new XAttribute(Namespaces.Table + "name", $"'{iri.Replace("'", "''", StringComparison.Ordinal)}'#${Quote(sheet.Name)}"),
                    new XAttribute(Namespaces.Table + "print", "false"));
                styles.WriteHidden(table);
                table.Add(new XElement(Namespaces.Table + "table-source",
                    new XAttribute(Xlink + "type", "simple"),
                    new XAttribute(Xlink + "href", iri),
                    new XAttribute(Namespaces.Table + "table-name", sheet.Name),
                    new XAttribute(Namespaces.Table + "mode", CopyResultsOnly)));
                var cells = sheet.Cells.Where(pair => pair.Value.Kind is not ValueKind.Error and not ValueKind.Empty).ToList();
                var columns = cells.Count == 0 ? 1 : cells.Max(pair => pair.Key.Column) + 1;
                table.Add(new XElement(Namespaces.Table + "table-column", new XAttribute(Namespaces.Table + "number-columns-repeated", columns)));
                table.Add(Rows(cells));
                yield return table;
            }
        }
    }

    public XElement? Build(Workbook workbook)
    {
        var errors = workbook.ExternalBooks.All
            .Select(book => (Book: book, Sheets: book.Sheets
                .Select(sheet => (Sheet: sheet, Errors: sheet.Cells.Where(pair => pair.Value.Kind == ValueKind.Error).OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column).ToList()))
                .Where(entry => entry.Errors.Count > 0).ToList()))
            .Where(entry => entry.Sheets.Count > 0 || entry.Book.Names.Count > 0).ToList();
        if (errors.Count == 0) return null;
        return new XElement(Ours + "external-books", errors.Select(book =>
            new XElement(Ours + "external-book", new XAttribute(Ours + "target", _uris.Of(book.Book.Target)),
                book.Book.Names.Select(pair => new XElement(Ours + "external-name", new XAttribute(Ours + "name", pair.Key), new XAttribute(Ours + "expression", _formulas.ToOdfExpression("=" + pair.Value.TrimStart('='))))),
                book.Sheets.Select(sheet => new XElement(Ours + "external-sheet", new XAttribute(Ours + "name", sheet.Sheet.Name),
                    sheet.Errors.Select(pair => Cell(pair.Key, pair.Value)))))));
    }

    public bool IsCacheTable(XElement table) =>
        table.Element(Namespaces.Table + "table-source") is { } source
        && (string?)source.Attribute(Namespaces.Table + "mode") == CopyResultsOnly
        && (string?)table.Attribute(Namespaces.Table + "name") is { Length: > 3 } name && name[0] == '\'' && name.Contains("'#", StringComparison.Ordinal);

    public void Read(XDocument content, Workbook workbook)
    {
        foreach (var table in content.Descendants(Namespaces.Table + "table").Where(IsCacheTable))
        {
            var name = (string)table.Attribute(Namespaces.Table + "name")!;
            var close = name.LastIndexOf("'#", StringComparison.Ordinal);
            var target = name[1..close].Replace("''", "'", StringComparison.Ordinal);
            var source = table.Element(Namespaces.Table + "table-source")!;
            var sheetName = (string?)source.Attribute(Namespaces.Table + "table-name") is { Length: > 0 } named ? named : Unquote(name[(close + 2)..].TrimStart('$'));
            var cached = workbook.ExternalBooks.Book(target).Sheet(sheetName);
            ReadRows(table, cached);
        }
        foreach (var book in content.Descendants(Ours + "external-book"))
        {
            if ((string?)book.Attribute(Ours + "target") is not { Length: > 0 } target) continue;
            var model = workbook.ExternalBooks.Book(target);
            foreach (var name in book.Elements(Ours + "external-name"))
                if ((string?)name.Attribute(Ours + "name") is { Length: > 0 } key && (string?)name.Attribute(Ours + "expression") is { Length: > 0 } expression)
                    model.Names[key] = _formulas.ToInternalExpression(expression);
            foreach (var sheet in book.Elements(Ours + "external-sheet"))
            {
                var cached = model.Sheet((string?)sheet.Attribute(Ours + "name") ?? string.Empty);
                foreach (var cell in sheet.Elements(Ours + "cell"))
                    if (CellAddress.TryParseA1((string?)cell.Attribute(Ours + "address") ?? string.Empty, out var address))
                        cached.Cells[address] = Value(cell);
            }
        }
    }

    private IEnumerable<XElement> Rows(List<KeyValuePair<CellAddress, CellValue>> cells)
    {
        if (cells.Count == 0)
        {
            yield return new XElement(Namespaces.Table + "table-row", new XElement(Namespaces.Table + "table-cell"));
            yield break;
        }
        var next = 0;
        foreach (var row in cells.GroupBy(pair => pair.Key.Row).OrderBy(group => group.Key))
        {
            if (row.Key > next)
                yield return new XElement(Namespaces.Table + "table-row",
                    new XAttribute(Namespaces.Table + "number-rows-repeated", row.Key - next), new XElement(Namespaces.Table + "table-cell"));
            var element = new XElement(Namespaces.Table + "table-row");
            var column = 0;
            foreach (var (address, value) in row.OrderBy(pair => pair.Key.Column))
            {
                if (address.Column > column)
                    element.Add(new XElement(Namespaces.Table + "table-cell", new XAttribute(Namespaces.Table + "number-columns-repeated", address.Column - column)));
                element.Add(NativeCell(value));
                column = address.Column + 1;
            }
            yield return element;
            next = row.Key + 1;
        }
    }

    private XElement NativeCell(CellValue value) => value.Kind switch
    {
        ValueKind.Number => new XElement(Namespaces.Table + "table-cell",
            new XAttribute(Namespaces.Office + "value-type", "float"),
            new XAttribute(Namespaces.Office + "value", value.AsNumber().ToString("R", CultureInfo.InvariantCulture)),
            new XElement(Namespaces.Text + "p", value.AsNumber().ToString(CultureInfo.InvariantCulture))),
        ValueKind.Boolean => new XElement(Namespaces.Table + "table-cell",
            new XAttribute(Namespaces.Office + "value-type", "boolean"),
            new XAttribute(Namespaces.Office + "boolean-value", value.AsBoolean() ? "true" : "false"),
            new XElement(Namespaces.Text + "p", value.AsBoolean() ? "TRUE" : "FALSE")),
        _ => new XElement(Namespaces.Table + "table-cell",
            new XAttribute(Namespaces.Office + "value-type", "string"),
            value.AsText().Split('\n').Select(line => new XElement(Namespaces.Text + "p", line))),
    };

    private void ReadRows(XElement table, ExternalSheet cached)
    {
        var row = 0;
        foreach (var element in table.Descendants(Namespaces.Table + "table-row"))
        {
            var rows = Math.Max(1, Repeat(element, "number-rows-repeated"));
            var column = 0;
            foreach (var cell in element.Elements().Where(item => item.Name == Namespaces.Table + "table-cell" || item.Name == Namespaces.Table + "covered-table-cell"))
            {
                var columns = Math.Max(1, Repeat(cell, "number-columns-repeated"));
                if (NativeValue(cell) is { } value)
                    for (var offset = 0; offset < Math.Min(rows, 64); offset++)
                        for (var across = 0; across < Math.Min(columns, 64); across++)
                            if (row + offset < CellAddress.MaxRows && column + across < CellAddress.MaxColumns)
                                cached.Cells[new CellAddress(row + offset, column + across)] = value;
                column += columns;
            }
            row += rows;
            if (row >= CellAddress.MaxRows) return;
        }
    }

    private int Repeat(XElement element, string name) =>
        int.TryParse((string?)element.Attribute(Namespaces.Table + name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 1;

    private CellValue? NativeValue(XElement cell)
    {
        var type = (string?)cell.Attribute(Namespaces.Office + "value-type");
        return type switch
        {
            "float" or "percentage" or "currency" when double.TryParse((string?)cell.Attribute(Namespaces.Office + "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => CellValue.Number(number),
            "boolean" => CellValue.Boolean((string?)cell.Attribute(Namespaces.Office + "boolean-value") == "true"),
            "string" => CellValue.Text(string.Join('\n', cell.Elements(Namespaces.Text + "p").Select(paragraph => paragraph.Value))),
            _ => null,
        };
    }

    private string Quote(string sheet) =>
        sheet.All(character => char.IsLetterOrDigit(character) || character == '_') && sheet.Length > 0 && !char.IsAsciiDigit(sheet[0])
            ? sheet
            : $"'{sheet.Replace("'", "''", StringComparison.Ordinal)}'";

    private string Unquote(string sheet) =>
        sheet.Length >= 2 && sheet[0] == '\'' && sheet[^1] == '\'' ? sheet[1..^1].Replace("''", "'", StringComparison.Ordinal) : sheet;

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
