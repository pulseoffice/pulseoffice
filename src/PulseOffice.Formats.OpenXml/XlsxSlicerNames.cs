using PulseOffice.Document.Slicers;
using PulseOffice.Sheets;

namespace PulseOffice.Formats.OpenXml;

internal sealed record XlsxNamedSlicer(Worksheet Sheet, PlacedObject Placed, DataFilterObject Content, string Name);

internal sealed class XlsxSlicerNames
{
    private readonly List<XlsxNamedSlicer> _slicers = [];

    public XlsxSlicerNames(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var tables = new XlsxTablePlanner().Plan(workbook);
        var fields = new XlsxPivotSlicedFields(workbook);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sheet in workbook.Sheets)
            foreach (var placed in sheet.Objects)
            {
                if (placed.Content is not DataFilterObject content) continue;
                if (!Writable(content, workbook, tables, fields))
                {
                    Unwritable++;
                    continue;
                }

                var wanted = content.Name is { Length: > 0 } name ? name : content.Caption.Length > 0 ? content.Caption : content.Target.FieldName;
                var unique = wanted;
                for (var number = 1; !taken.Add(unique); number++) unique = $"{wanted} {number}";
                _slicers.Add(new XlsxNamedSlicer(sheet, placed, content, unique));
            }
    }

    public IReadOnlyList<XlsxNamedSlicer> Slicers => _slicers;

    public int Unwritable { get; }

    private bool Writable(DataFilterObject content, Workbook workbook, XlsxTablePlan tables, XlsxPivotSlicedFields fields) =>
        content.Target.TableName is { } table
            ? content is SlicerObject && tables.Writes(table)
            : workbook.Pivots.Any(pivot => content.Target.PivotIds.Contains(pivot.Id)
                && (pivot.IsExternal || workbook.FindSheet(pivot.SourceSheet) is not null)
                && workbook.FindSheet(pivot.DestinationSheet) is not null
                && fields.Resolve(pivot, content.Target) is not null);
}
