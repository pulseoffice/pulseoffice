using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

internal sealed record OdfPivotGrouping(DateGrouping DateGrouping, bool DatePartOnly, double? NumericGroupInterval, IReadOnlyList<PivotItemGroup> ManualGroups)
{
    public PivotGroupBounds? Bounds { get; init; }
}

internal sealed class OdfPivotLevelReader(XElement table, IReadOnlyList<string> headers, XNamespace extension, CalculationSettings calendar)
{
    private readonly TokenMap<DateGrouping> _dateParts = CreateDateParts();

    private readonly Dictionary<string, XElement> _fields = table.Elements(Namespaces.Table + "data-pilot-field")
        .Where(field => field.Attribute(Namespaces.Table + "orientation")?.Value != "data" && field.Attribute(Namespaces.Table + "is-data-layout-field")?.Value != "true" && field.Attribute(Namespaces.Table + "source-field-name") is not null)
        .GroupBy(field => field.Attribute(Namespaces.Table + "source-field-name")!.Value, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

    public static TokenMap<DateGrouping> CreateDateParts() => new(DateGrouping.None, "",
        (DateGrouping.Seconds, "seconds"), (DateGrouping.Minutes, "minutes"), (DateGrouping.Hours, "hours"),
        (DateGrouping.Days, "days"), (DateGrouping.Months, "months"), (DateGrouping.Quarters, "quarters"),
        (DateGrouping.Years, "years"));

    public string SourceOf(string name)
    {
        for (var steps = 0; steps < _fields.Count && !headers.Contains(name); steps++)
        {
            if (BaseOf(name) is not { } below || below == name) break;
            name = below;
        }
        return name;
    }

    public OdfPivotGrouping? Of(XElement field)
    {
        if (GroupsOf(field) is not { } groups) return null;
        var dates = _dateParts.Value(groups.Attribute(Namespaces.Table + "grouped-by")?.Value);
        if (dates != DateGrouping.None)
            return new OdfPivotGrouping(dates, PartOnly(groups), null, []) { Bounds = Bounds(DateBound(groups, "date-start"), DateBound(groups, "date-end")) };
        var name = field.Attribute(Namespaces.Table + "source-field-name")!.Value;
        if (groups.Elements(Namespaces.Table + "data-pilot-group").Any()) return new OdfPivotGrouping(DateGrouping.None, false, null, Flattened(name, _fields.Count));
        return new OdfPivotGrouping(DateGrouping.None, false, Interval(groups), []) { Bounds = Bounds(NumberBound(groups, "start"), NumberBound(groups, "end")) };
    }

    private PivotGroupBounds? Bounds(double? start, double? end) => start is null && end is null ? null : new PivotGroupBounds(start, end);

    private double? NumberBound(XElement groups, string name) =>
        double.TryParse(groups.Attribute(Namespaces.Table + name)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : null;

    private double? DateBound(XElement groups, string name) =>
        DateTime.TryParseExact(groups.Attribute(Namespaces.Table + name)?.Value, ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? calendar.SerialOf(date) : null;

    public IReadOnlyList<PivotDateRange> DateRanges() =>
        [.. table.Elements(extension + "date-range")
            .Select(range => (Name: range.Attribute(extension + "name")?.Value, First: DateOf(range, "first"), Last: DateOf(range, "last")))
            .Where(range => range is { Name: not null, First: not null, Last: not null })
            .Select(range => new PivotDateRange(range.Name!, range.First!.Value, range.Last!.Value))];

    private DateOnly? DateOf(XElement range, string name) =>
        DateOnly.TryParseExact(range.Attribute(extension + name)?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private XElement? GroupsOf(XElement field) => field.Element(Namespaces.Table + "data-pilot-groups");

    private string? BaseOf(string name) =>
        _fields.TryGetValue(name, out var field) ? GroupsOf(field)?.Attribute(Namespaces.Table + "source-field-name")?.Value : null;

    private bool PartOnly(XElement groups) => groups.Attribute(extension + "date-items")?.Value switch
    {
        "calendar" => false,
        "part" => true,
        _ => !(table.Attribute(Namespaces.Table + "application-data")?.Value is { Length: 32 } id && Guid.TryParseExact(id, "N", out _)),
    };

    private double? Interval(XElement groups) =>
        double.TryParse(groups.Attribute(Namespaces.Table + "step")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var step)
        && double.IsFinite(step) && step > 0 ? step : null;

    private List<PivotItemGroup> Flattened(string name, int depth)
    {
        if (depth < 0 || !_fields.TryGetValue(name, out var field) || GroupsOf(field) is not { } groups) return [];
        var below = BaseOf(name) is { } known && known != name && !headers.Contains(known)
            ? Flattened(known, depth - 1).ToDictionary(group => group.Name, group => group.Items, StringComparer.Ordinal)
            : [];
        return [.. groups.Elements(Namespaces.Table + "data-pilot-group")
            .Select(group => new PivotItemGroup(
                group.Attribute(Namespaces.Table + "name")?.Value ?? string.Empty,
                [.. group.Elements(Namespaces.Table + "data-pilot-group-member")
                    .Select(member => member.Attribute(Namespaces.Table + "name")?.Value)
                    .OfType<string>()
                    .SelectMany(member => below.TryGetValue(member, out var items) ? items : [member, PivotValues.TextKeyOf(member)])
                    .Distinct(StringComparer.Ordinal)]))
            .Where(group => group.Name.Length > 0 && group.Items.Count > 0)];
    }
}
