using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Tables;
using PulseOffice.Sheets;

namespace PulseOffice.Formats.Odf;

public sealed class OdfTableProperties
{
    private static readonly XNamespace Pulse = "urn:pulseoffice:spreadsheet";

    public void Write(XElement element, DatabaseRange range)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(range);
        if (range.StyleName is { Length: > 0 } style) element.Add(new XAttribute(Pulse + "table-style", style));
        if (range.Banding is { } banding)
            element.Add(new XAttribute(Pulse + "table-options", string.Join(' ', Options(banding))));
        foreach (var column in range.CalculatedColumns.OrderBy(column => column.ColumnOffset))
            element.Add(new XElement(Pulse + "calculated-column",
                new XAttribute(Pulse + "column", column.ColumnOffset.ToString(CultureInfo.InvariantCulture)),
                new XAttribute(Pulse + "formula", column.Formula)));
        foreach (var total in range.HiddenTotals.OrderBy(total => total.ColumnOffset))
            element.Add(new XElement(Pulse + "hidden-total",
                new XAttribute(Pulse + "column", total.ColumnOffset.ToString(CultureInfo.InvariantCulture)),
                total.Subtotal is { } code ? new XAttribute(Pulse + "subtotal", code.ToString(CultureInfo.InvariantCulture)) : null,
                total.Formula is { Length: > 0 } formula ? new XAttribute(Pulse + "formula", formula) : null,
                total.Label is { Length: > 0 } label ? new XAttribute(Pulse + "label", label) : null));
    }

    public DatabaseRange Read(XElement element, DatabaseRange range)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(range);
        var options = ((string?)element.Attribute(Pulse + "table-options"))?.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        return range with
        {
            StyleName = (string?)element.Attribute(Pulse + "table-style") is { Length: > 0 } style ? style : range.StyleName,
            Banding = options is null ? range.Banding : new TableBanding
            {
                BandedRows = options.Contains("rows"),
                BandedColumns = options.Contains("columns"),
                FirstColumn = options.Contains("first-column"),
                LastColumn = options.Contains("last-column"),
                LastRow = range.HasTotalsRow,
            },
            CalculatedColumns = [.. element.Elements(Pulse + "calculated-column")
                .Select(column => (Offset: int.TryParse((string?)column.Attribute(Pulse + "column"), NumberStyles.None, CultureInfo.InvariantCulture, out var offset) ? offset : -1,
                    Formula: (string?)column.Attribute(Pulse + "formula")))
                .Where(column => column.Offset >= 0 && column.Offset < range.Range.ColumnCount && column.Formula is { Length: > 0 })
                .Select(column => new TableCalculatedColumn(column.Offset, column.Formula!))],
            HiddenTotals = range.HasTotalsRow ? [] : [.. element.Elements(Pulse + "hidden-total").Select(total => Total(total, range)).OfType<TableTotal>()],
        };
    }

    private TableTotal? Total(XElement element, DatabaseRange range)
    {
        if (!int.TryParse((string?)element.Attribute(Pulse + "column"), NumberStyles.None, CultureInfo.InvariantCulture, out var offset)
            || offset >= range.Range.ColumnCount) return null;
        var code = int.TryParse((string?)element.Attribute(Pulse + "subtotal"), NumberStyles.None, CultureInfo.InvariantCulture, out var subtotal) ? subtotal : (int?)null;
        var formula = (string?)element.Attribute(Pulse + "formula");
        var label = (string?)element.Attribute(Pulse + "label");
        return code is null && string.IsNullOrEmpty(formula) && string.IsNullOrEmpty(label) ? null : new TableTotal(offset, code, formula, label);
    }

    private IEnumerable<string> Options(TableBanding banding)
    {
        if (banding.BandedRows) yield return "rows";
        if (banding.BandedColumns) yield return "columns";
        if (banding.FirstColumn) yield return "first-column";
        if (banding.LastColumn) yield return "last-column";
    }
}
