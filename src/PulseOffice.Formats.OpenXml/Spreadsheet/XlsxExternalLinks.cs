using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Book = PulseOffice.Sheets.Workbook;
using ModelValue = PulseOffice.Sheets.Values.CellValue;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxExternalLinks(PulseOffice.Sheets.Engine.Operations.IExternalBookLinks links)
{

    private const string LinkPathType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/externalLinkPath";

    private static readonly Regex IndexedBook = new(
        @"(?<![A-Za-z0-9_\]])(?:'\[(?<qn>[0-9]+)\](?<qsheet>(?:[^']|'')+)'|\[(?<n>[0-9]+)\](?<sheet>[A-Za-z_][A-Za-z0-9_]*))(?=[.!])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex NamedBook = new(
        @"'\[(?<book>[^\]']+)\](?<sheet>(?:[^']|'')+)'(?=[.!])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private readonly XlsxCellValueText _values = new();

    public void Read(WorkbookPart workbookPart, Book workbook)
    {
        var references = workbookPart.Workbook?.GetFirstChild<ExternalReferences>()?.Elements<ExternalReference>().ToList() ?? [];
        var targets = new Dictionary<int, string>();
        for (var index = 0; index < references.Count; index++)
        {
            if (references[index].Id?.Value is not { } id || !workbookPart.TryGetPartById(id, out var part) || part is not ExternalWorkbookPart external) continue;
            if (external.ExternalLink?.GetFirstChild<ExternalBook>() is not { } book || book.Id?.Value is not { } bookId) continue;
            if (external.ExternalRelationships.FirstOrDefault(relationship => relationship.Id == bookId) is not { } relationship) continue;
            var target = Uri.UnescapeDataString(relationship.Uri.OriginalString);
            targets[index + 1] = target;
            var model = workbook.ExternalBooks.Book(target);
            var names = book.SheetNames?.Elements<SheetName>().Select(name => name.Val?.Value ?? string.Empty).ToList() ?? [];
            foreach (var name in names) model.Sheet(name);
            foreach (var data in book.SheetDataSet?.Elements<ExternalSheetData>() ?? [])
            {
                if (data.SheetId?.Value is not { } sheetId || sheetId >= names.Count) continue;
                var sheet = model.Sheet(names[(int)sheetId]);
                foreach (var cell in data.Elements<ExternalRow>().SelectMany(row => row.Elements<ExternalCell>()))
                    if (cell.CellReference?.Value is { } reference && CellAddress.TryParseA1(reference, out var address))
                        sheet.Cells[address] = _values.Read(cell.DataType?.Value, cell.Xstring?.Text);
            }
        }
        if (targets.Count == 0) return;

        foreach (var sheet in workbook.Sheets)
            foreach (var (address, cell) in sheet.NonEmptyCells().Where(pair => pair.Value.Formula?.Contains('[', StringComparison.Ordinal) == true).ToList())
                sheet[address] = cell with { Formula = Named(cell.Formula!, targets) };
    }

    public string Named(string formula, IReadOnlyDictionary<int, string> targets) =>
        IndexedBook.Replace(formula, match =>
        {
            var quoted = match.Groups["qn"].Success;
            var index = int.Parse(quoted ? match.Groups["qn"].Value : match.Groups["n"].Value, CultureInfo.InvariantCulture);
            if (!targets.TryGetValue(index, out var target)) return match.Value;
            var sheet = quoted ? match.Groups["qsheet"].Value : match.Groups["sheet"].Value;
            return $"'[{target.Replace("'", "''", StringComparison.Ordinal)}]{sheet}'";
        });

    public XlsxExternalPlan Plan(Book workbook)
    {
        var books = workbook.ExternalBooks.All.Select(book => book.Target).ToList();
        foreach (var use in links.Uses(workbook))
            if (!books.Contains(use.Target)) books.Add(use.Target);
        return new XlsxExternalPlan(books);
    }

    public string Indexed(string formula, XlsxExternalPlan plan) =>
        plan.Books.Count == 0 ? formula : NamedBook.Replace(formula, match =>
        {
            var index = plan.Books.IndexOf(Unquoted(match.Groups["book"].Value));
            if (index < 0) return match.Value;
            var sheet = match.Groups["sheet"].Value;
            return IsPlain(sheet) ? $"[{index + 1}]{sheet}" : $"'[{index + 1}]{sheet}'";
        });

    public void Write(WorkbookPart workbookPart, Book workbook, XlsxExternalPlan plan, DocumentFormat.OpenXml.OpenXmlElement after)
    {
        if (plan.Books.Count == 0) return;
        var references = new ExternalReferences();
        var uses = links.Uses(workbook);
        foreach (var target in plan.Books)
        {
            var part = workbookPart.AddNewPart<ExternalWorkbookPart>();
            var relationship = part.AddExternalRelationship(LinkPathType, new Uri(target, UriKind.RelativeOrAbsolute));
            var model = workbook.ExternalBooks.Find(target);
            var sheets = model?.Sheets ?? [];
            var names = sheets.Select(sheet => sheet.Name)
                .Concat(uses.Where(use => use.Target == target).SelectMany(use => use.Sheets))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var dataSet = new SheetDataSet();
            for (var index = 0; index < names.Count; index++)
            {
                var data = new ExternalSheetData { SheetId = (uint)index };
                if (model?.Find(names[index]) is { } cached)
                    foreach (var row in cached.Cells.OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column).GroupBy(pair => pair.Key.Row))
                        data.AppendChild(new ExternalRow(row.Select(pair => Cell(pair.Key, pair.Value))) { RowIndex = (uint)row.Key + 1 });
                dataSet.AppendChild(data);
            }
            var book = new ExternalBook { Id = relationship.Id };
            if (names.Count > 0)
            {
                book.AppendChild(new SheetNames(names.Select(name => new SheetName { Val = name })));
                book.AppendChild(dataSet);
            }
            part.ExternalLink = new ExternalLink(book);
            references.AppendChild(new ExternalReference { Id = workbookPart.GetIdOfPart(part) });
        }
        after.InsertAfterSelf(references);
    }

    private ExternalCell Cell(CellAddress address, ModelValue value)
    {
        var (type, text) = _values.Write(value);
        return new ExternalCell(new Xstring(text)) { CellReference = address.ToA1(), DataType = type };
    }

    private static string Unquoted(string text) => text.Replace("''", "'", StringComparison.Ordinal);

    private static bool IsPlain(string sheet) =>
        sheet.Length > 0 && !char.IsAsciiDigit(sheet[0]) && sheet.All(character => char.IsLetterOrDigit(character) || character == '_');
}

internal sealed record XlsxExternalPlan(List<string> Books);

internal sealed class XlsxCellValueText
{
    private readonly XlsxCellCodec _codec = new();

    public ModelValue Read(CellValues? type, string? text)
    {
        if (text is null) return ModelValue.Empty;
        if (type == CellValues.Boolean) return ModelValue.Boolean(text == "1");
        if (type == CellValues.Error) return _codec.ErrorValue(text);
        if (type == CellValues.String || type == CellValues.InlineString || type == CellValues.SharedString) return ModelValue.Text(text);
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? ModelValue.Number(number) : ModelValue.Text(text);
    }

    public (CellValues? Type, string Text) Write(ModelValue value) => value.Kind switch
    {
        PulseOffice.Sheets.Values.ValueKind.Number => (null, value.AsNumber().ToString("R", CultureInfo.InvariantCulture)),
        PulseOffice.Sheets.Values.ValueKind.Boolean => (CellValues.Boolean, value.AsBoolean() ? "1" : "0"),
        PulseOffice.Sheets.Values.ValueKind.Error => (CellValues.Error, value.ToString()),
        _ => (CellValues.String, value.ToString()),
    };
}
