using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxSortStateCodec
{
    private const int MaxConditions = 64;
    private const string ExtensionUri = "{5B0E8C2A-7D4F-4E61-9C3B-2F8A1D6E4B70}";
    private const string Namespace = "urn:pulseoffice:sort-order";
    private const string Prefix = "pso";

    private readonly SpreadsheetColours _colours = new();

    public SortState? Build(CellRange range, bool hasHeader, SortSettings? sort, XlsxConditionalMapper? formats = null)
    {
        if (sort is null || !sort.FitsWithin(range)) return null;
        var data = new SheetRangeSort(range, hasHeader, sort).Data;
        var state = new SortState
        {
            Reference = Reference(data),
            CaseSensitive = sort.CaseSensitive ? true : null,
            ColumnSort = sort.LeftToRight ? true : null,
        };
        var orders = new OpenXmlUnknownElement(Prefix, "orders", Namespace);
        var index = 0;
        foreach (var field in sort.Fields.Take(MaxConditions))
        {
            if (field.CustomOrder is { } items && items.Any(item => item.Contains(',', StringComparison.Ordinal)))
                orders.AppendChild(Order(index, items));
            if (field.Mark is { } stored) orders.AppendChild(Mark(index, stored));
            index++;
            var key = sort.LeftToRight
                ? new CellRange(new CellAddress(range.Start.Row + field.ColumnOffset, data.Start.Column), new CellAddress(range.Start.Row + field.ColumnOffset, data.End.Column))
                : new CellRange(new CellAddress(data.Start.Row, range.Start.Column + field.ColumnOffset), new CellAddress(data.End.Row, range.Start.Column + field.ColumnOffset));
            var condition = new SortCondition
            {
                Reference = Reference(key),
                Descending = field.Ascending ? null : true,
                CustomList = field.CustomOrder is { Count: > 0 } order ? string.Join(',', order) : null,
            };
            if (field.Mark is { } mark) Describe(condition, mark, formats);
            state.Append(condition);
        }
        if (sort.Natural) orders.SetAttribute(new OpenXmlAttribute("natural", string.Empty, "1"));
        if (orders.HasChildren || sort.Natural) state.Append(new ExtensionList(new Extension(orders) { Uri = ExtensionUri }));
        return state;
    }

    private void Describe(SortCondition condition, SortMark mark, XlsxConditionalMapper? formats)
    {
        switch (mark.Basis)
        {
            case SortBasis.CellColor:
                condition.SortBy = SortByValues.CellColor;
                if (formats is not null) condition.FormatId = formats.InternColour(mark.ColorHex ?? "#FFFFFF");
                break;
            case SortBasis.FontColor:
                condition.SortBy = SortByValues.FontColor;
                if (formats is not null) condition.FormatId = formats.InternColour(mark.ColorHex ?? PulseOffice.Sheets.Styling.CellFont.Default.ColorHex);
                break;
            case SortBasis.Icon when mark.Icon is { } icon:
                condition.SortBy = SortByValues.Icon;
                var set = new IconSetValues(icon.Set);
                if (((IEnumValue)set).IsValid) condition.IconSet = set;
                condition.IconId = (uint)Math.Max(icon.Index, 0);
                break;
        }
    }

    private OpenXmlUnknownElement Mark(int condition, SortMark mark)
    {
        var element = new OpenXmlUnknownElement(Prefix, "mark", Namespace);
        element.SetAttribute(new OpenXmlAttribute("condition", string.Empty, condition.ToString(CultureInfo.InvariantCulture)));
        element.SetAttribute(new OpenXmlAttribute("basis", string.Empty, mark.Basis.ToString()));
        if (mark.ColorHex is { } color) element.SetAttribute(new OpenXmlAttribute("color", string.Empty, color));
        if (mark.Icon is { } icon)
        {
            element.SetAttribute(new OpenXmlAttribute("set", string.Empty, icon.Set));
            element.SetAttribute(new OpenXmlAttribute("index", string.Empty, icon.Index.ToString(CultureInfo.InvariantCulture)));
        }
        return element;
    }

    private Dictionary<int, SortMark> Marks(SortState state)
    {
        var marks = new Dictionary<int, SortMark>();
        foreach (var element in Stored(state).Where(element => element.LocalName == "mark"))
        {
            if (!int.TryParse(Attribute(element, "condition"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var condition)
                || !Enum.TryParse<SortBasis>(Attribute(element, "basis"), out var basis) || basis == SortBasis.Values) continue;
            var icon = Attribute(element, "set") is { } set && int.TryParse(Attribute(element, "index"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var at)
                ? new PulseOffice.Sheets.Formatting.ConditionalIconChoice(set, at) : null;
            marks[condition] = new SortMark(basis, Attribute(element, "color"), icon);
        }
        return marks;
    }

    private IEnumerable<OpenXmlElement> Stored(SortState state) =>
        state.GetFirstChild<ExtensionList>()?.Elements<Extension>()
            .Where(extension => extension.Uri?.Value == ExtensionUri)
            .SelectMany(extension => extension.ChildElements)
            .Where(element => element.NamespaceUri == Namespace && element.LocalName == "orders")
            .SelectMany(element => element.ChildElements)
            .Where(element => element.NamespaceUri == Namespace) ?? [];

    private SortMark? MarkOf(SortCondition condition, IReadOnlyList<DifferentialFormat>? formats)
    {
        var by = condition.SortBy?.Value;
        if (by is null || by == SortByValues.Value) return null;
        if (by == SortByValues.Icon)
            return new SortMark(SortBasis.Icon, Icon: new PulseOffice.Sheets.Formatting.ConditionalIconChoice(
                condition.IconSet?.Value is { } set ? ((IEnumValue)set).Value : "3Arrows", (int)(condition.IconId?.Value ?? 0)));
        var cell = by == SortByValues.CellColor;
        var format = condition.FormatId?.Value is { } id && formats is not null && id < formats.Count ? formats[(int)id] : null;
        if (format is null) return null;
        var fill = format.Fill?.PatternFill;
        var hex = cell
            ? _colours.Parse(fill?.ForegroundColor?.Rgb?.Value) ?? _colours.Parse(fill?.BackgroundColor?.Rgb?.Value)
            : _colours.Parse(format.Font?.Color?.Rgb?.Value) ?? _colours.Parse(fill?.ForegroundColor?.Rgb?.Value);
        return new SortMark(cell ? SortBasis.CellColor : SortBasis.FontColor, hex?.ToUpperInvariant());
    }

    private OpenXmlUnknownElement Order(int condition, IReadOnlyList<string> items)
    {
        var order = new OpenXmlUnknownElement(Prefix, "order", Namespace);
        order.SetAttribute(new OpenXmlAttribute("condition", string.Empty, condition.ToString(CultureInfo.InvariantCulture)));
        foreach (var item in items)
        {
            var entry = new OpenXmlUnknownElement(Prefix, "item", Namespace);
            entry.SetAttribute(new OpenXmlAttribute("value", string.Empty, item));
            order.AppendChild(entry);
        }
        return order;
    }

    private bool Natural(SortState state) =>
        state.GetFirstChild<ExtensionList>()?.Elements<Extension>()
            .Where(extension => extension.Uri?.Value == ExtensionUri)
            .SelectMany(extension => extension.ChildElements)
            .Any(element => element.NamespaceUri == Namespace && element.LocalName == "orders" && Attribute(element, "natural") == "1") == true;

    private Dictionary<int, IReadOnlyList<string>> Orders(SortState state)
    {
        var orders = new Dictionary<int, IReadOnlyList<string>>();
        var stored = state.GetFirstChild<ExtensionList>()?.Elements<Extension>()
            .Where(extension => extension.Uri?.Value == ExtensionUri)
            .SelectMany(extension => extension.ChildElements)
            .Where(element => element.NamespaceUri == Namespace && element.LocalName == "orders")
            .SelectMany(element => element.ChildElements)
            .Where(element => element.NamespaceUri == Namespace && element.LocalName == "order") ?? [];
        foreach (var order in stored)
            if (int.TryParse(Attribute(order, "condition"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var condition))
                orders[condition] = [.. order.ChildElements.Where(element => element.LocalName == "item").Select(element => Attribute(element, "value") ?? string.Empty)];
        return orders;
    }

    private string? Attribute(OpenXmlElement element, string name) =>
        element.GetAttributes().Where(attribute => attribute.LocalName == name).Select(attribute => attribute.Value).FirstOrDefault();

    public SortState? Build(SheetRangeSort? remembered, XlsxConditionalMapper? formats = null) =>
        remembered is null ? null : Build(remembered.Range, remembered.HasHeader, remembered.Settings, formats);

    public SortSettings? Read(SortState? state, CellRange range, IReadOnlyList<DifferentialFormat>? formats = null)
    {
        if (state is null) return null;
        var leftToRight = state.ColumnSort?.Value == true;
        var fields = new List<SortField>();
        var orders = Orders(state);
        var marks = Marks(state);
        var index = -1;
        foreach (var condition in state.Elements<SortCondition>().Take(MaxConditions))
        {
            index++;
            if (condition.Reference?.Value is not { } reference || Parse(reference) is not { } area) continue;
            var offset = leftToRight ? area.Start.Row - range.Start.Row : area.Start.Column - range.Start.Column;
            if (offset < 0 || offset >= (leftToRight ? range.RowCount : range.ColumnCount)) continue;
            var field = new SortField(offset, condition.Descending?.Value != true);
            if (condition.CustomList?.Value is { Length: > 0 } list)
                field = field with
                {
                    CustomOrder = orders.TryGetValue(index, out var stored) && string.Join(',', stored) == list ? stored : list.Split(','),
                };
            if ((marks.TryGetValue(index, out var kept) ? kept : MarkOf(condition, formats)) is { } mark) field = field with { Mark = mark };
            else if (condition.SortBy?.Value is { } by && by != SortByValues.Value) continue;
            fields.Add(field);
        }
        return fields.Count == 0 ? null : new SortSettings
        {
            Fields = fields,
            CaseSensitive = state.CaseSensitive?.Value == true,
            Natural = Natural(state),
            Orientation = leftToRight ? SortOrientation.LeftToRight : SortOrientation.TopToBottom,
        };
    }

    public SheetRangeSort? ReadPlain(SortState? state, IReadOnlyList<DifferentialFormat>? formats = null)
    {
        if (state?.Reference?.Value is not { } reference || Parse(reference) is not { } range) return null;
        return Read(state, range, formats) is { } settings ? new SheetRangeSort(range, false, settings) : null;
    }

    public CellRange? Area(SortState? state) => state?.Reference?.Value is { } reference ? Parse(reference) : null;

    private string Reference(CellRange range) => $"{range.Start.ToA1()}:{range.End.ToA1()}";

    private CellRange? Parse(string reference)
    {
        var plain = reference.Replace("$", string.Empty, StringComparison.Ordinal);
        if (CellRange.TryParseA1(plain, out var range)) return range;
        return CellAddress.TryParseA1(plain, out var single) ? new CellRange(single, single) : null;
    }
}
