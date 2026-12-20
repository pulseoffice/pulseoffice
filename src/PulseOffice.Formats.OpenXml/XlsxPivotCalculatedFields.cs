using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotCalculatedFields
{
    private readonly OoxmlTextEscape _escape = new();

    public List<PivotField> Of(PivotDefinition pivot) => [.. pivot.Fields.Where(field => field.IsCalculated)];

    public IEnumerable<CacheField> CacheFields(PivotDefinition pivot) =>
        Of(pivot).Select(field => new CacheField
        {
            Name = _escape.Encode(field.SourceName),
            NumberFormatId = 0,
            Formula = field.Formula!.TrimStart().TrimStart('='),
            DatabaseField = false,
        });

    public int IndexOf(PivotDefinition pivot, PivotField field, int firstIndex) =>
        firstIndex + Of(pivot).FindIndex(candidate => ReferenceEquals(candidate, field) || candidate == field);

    public IEnumerable<DocumentFormat.OpenXml.Spreadsheet.PivotField> PivotFields(PivotDefinition pivot, bool compact, bool outline) =>
        Of(pivot).Select(field => new DocumentFormat.OpenXml.Spreadsheet.PivotField
        {
            ShowAll = false,
            Compact = compact ? null : false,
            Outline = outline ? null : false,
            DataField = field.Area == PivotArea.Value ? true : null,
            DragToRow = false,
            DragToColumn = false,
            DragToPage = false,
        });

    public string? FormulaOf(CacheField cacheField) =>
        cacheField.Formula?.Value is { Length: > 0 } text ? "=" + text : null;

    public void AddUnused(List<PivotField> fields, IEnumerable<CacheField> cacheFields)
    {
        foreach (var unused in cacheFields.Where(cacheField => FormulaOf(cacheField) is not null))
        {
            var name = _escape.Decode(unused.Name?.Value ?? string.Empty);
            if (fields.Any(field => field.IsCalculated && field.SourceName == name)) continue;
            fields.Add(new PivotField { SourceName = name, SourceColumnIndex = -1, Formula = FormulaOf(unused) });
        }
    }
}
