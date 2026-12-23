using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

public sealed class OdsViewSettingsMapper
{
    private readonly XNamespace _config = "urn:oasis:names:tc:opendocument:xmlns:config:1.0";

    public IReadOnlyList<XElement> Build(Workbook workbook)
    {
        var frozen = workbook.Sheets.Where(sheet => sheet.Frozen.IsFrozen || HasViewSettings(sheet)).ToList();
        if (frozen.Count == 0 && workbook.ShowSheetTabs && workbook.ActiveSheetIndex() == 0) return [];

        return
        [
            new XElement(_config + "config-item-set", new XAttribute(_config + "name", "ooo:view-settings"),
                new XElement(_config + "config-item-map-indexed", new XAttribute(_config + "name", "Views"),
                    new XElement(_config + "config-item-map-entry",
                        Item("ViewId", "string", "view1"),
                        Item("ActiveTable", "string", workbook.Sheets.Count > 0 ? workbook.Sheets[workbook.ActiveSheetIndex()].Name : string.Empty),
                        Item("HasSheetTabs", "boolean", Flag(workbook.ShowSheetTabs)),
                        Item("HasColumnRowHeaders", "boolean", Flag(workbook.Sheets.All(sheet => sheet.ShowHeaders))),
                        new XElement(_config + "config-item-map-named", new XAttribute(_config + "name", "Tables"),
                            frozen.Select(Table))))),
        ];
    }

    public void Read(XDocument? settings, Workbook workbook)
    {
        var view = settings?.Descendants(_config + "config-item-map-indexed")
            .FirstOrDefault(map => (string?)map.Attribute(_config + "name") == "Views")?
            .Element(_config + "config-item-map-entry");
        if (view is null) return;
        workbook.ShowSheetTabs = Flag(view, "HasSheetTabs") ?? true;
        if (Item(view, "ActiveTable")?.Value is { } active && workbook.FindSheet(active) is { } activeSheet) workbook.ActiveSheet = activeSheet;
        var headers = Flag(view, "HasColumnRowHeaders") ?? true;
        foreach (var sheet in workbook.Sheets) sheet.ShowHeaders = headers;

        var tables = view.Elements(_config + "config-item-map-named")
            .FirstOrDefault(map => (string?)map.Attribute(_config + "name") == "Tables");
        if (tables is null) return;

        foreach (var entry in tables.Elements(_config + "config-item-map-entry"))
        {
            if (entry.Attribute(_config + "name")?.Value is not { } name || workbook.FindSheet(name) is not { } sheet) continue;
            var columns = Value(entry, "HorizontalSplitMode") == 2 ? Value(entry, "HorizontalSplitPosition") : 0;
            var rows = Value(entry, "VerticalSplitMode") == 2 ? Value(entry, "VerticalSplitPosition") : 0;
            sheet.Frozen = new FrozenPanes(
                Math.Clamp(rows, 0, Sheets.Addressing.CellAddress.MaxRows - 1),
                Math.Clamp(columns, 0, Sheets.Addressing.CellAddress.MaxColumns - 1));
            if (Item(entry, "ZoomValue") is not null && Value(entry, "ZoomValue") is > 0 and var percent) sheet.Zoom = Math.Clamp(percent / 100.0, 0.1, 4);
            if (Flag(entry, "ShowGrid") is { } grid) sheet.ShowGridLines = grid;
            if (Flag(entry, "HasColumnRowHeaders") is { } shown) sheet.ShowHeaders = shown;
            sheet.ShowFormulas = Flag(entry, "ShowFormulas") == true;
            sheet.Cursor = Cursor(entry, sheet.Frozen);
        }
    }

    private bool HasViewSettings(Worksheet sheet) => !sheet.Cursor.IsOrigin || Math.Abs(sheet.Zoom - 1) > 0.001 || !sheet.ShowGridLines || sheet.ShowFormulas || !sheet.ShowHeaders;

    private bool? Flag(XElement entry, string name) => Item(entry, name) is { } item
        ? !string.Equals(item.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase)
        : null;

    private string Flag(bool value) => value ? "true" : "false";

    private XElement? Item(XElement entry, string name) =>
        entry.Elements(_config + "config-item").FirstOrDefault(item => (string?)item.Attribute(_config + "name") == name);

    private XElement Table(Worksheet sheet)
    {
        var (rows, columns) = (sheet.Frozen.Rows, sheet.Frozen.Columns);
        var cursor = sheet.Cursor;
        var left = columns > 0 ? 0 : cursor.TopLeft.Column;
        var right = columns > 0 ? Math.Max(columns, cursor.TopLeft.Column) : 0;
        var top = rows > 0 ? 0 : cursor.TopLeft.Row;
        var bottom = rows > 0 ? Math.Max(rows, cursor.TopLeft.Row) : 0;
        return new XElement(_config + "config-item-map-entry", new XAttribute(_config + "name", sheet.Name),
            Item("CursorPositionX", "int", Text(cursor.Active.Column)),
            Item("CursorPositionY", "int", Text(cursor.Active.Row)),
            Item("HorizontalSplitMode", "short", columns > 0 ? "2" : "0"),
            Item("VerticalSplitMode", "short", rows > 0 ? "2" : "0"),
            Item("HorizontalSplitPosition", "int", Text(columns)),
            Item("VerticalSplitPosition", "int", Text(rows)),
            Item("ActiveSplitRange", "short", rows > 0 ? "2" : "3"),
            Item("PositionLeft", "int", Text(left)),
            Item("PositionRight", "int", Text(right)),
            Item("PositionTop", "int", Text(top)),
            Item("PositionBottom", "int", Text(bottom)),
            Item("ZoomType", "short", "0"),
            Item("ZoomValue", "int", Text((int)Math.Round(sheet.Zoom * 100))),
            Item("ShowGrid", "boolean", Flag(sheet.ShowGridLines)),
            Item("HasColumnRowHeaders", "boolean", Flag(sheet.ShowHeaders)),
            Item("ShowFormulas", "boolean", Flag(sheet.ShowFormulas)));
    }

    private SheetCursor Cursor(XElement entry, FrozenPanes frozen)
    {
        var active = new Sheets.Addressing.CellAddress(
            Math.Clamp(Value(entry, "CursorPositionY"), 0, Sheets.Addressing.CellAddress.MaxRows - 1),
            Math.Clamp(Value(entry, "CursorPositionX"), 0, Sheets.Addressing.CellAddress.MaxColumns - 1));
        var topLeft = new Sheets.Addressing.CellAddress(
            Math.Clamp(Value(entry, frozen.Rows > 0 ? "PositionBottom" : "PositionTop"), 0, Sheets.Addressing.CellAddress.MaxRows - 1),
            Math.Clamp(Value(entry, frozen.Columns > 0 ? "PositionRight" : "PositionLeft"), 0, Sheets.Addressing.CellAddress.MaxColumns - 1));
        return new SheetCursor(active, Sheets.Addressing.CellRange.Single(active), topLeft);
    }

    private XElement Item(string name, string type, string value) =>
        new(_config + "config-item", new XAttribute(_config + "name", name), new XAttribute(_config + "type", type), value);

    private int Value(XElement entry, string name) =>
        int.TryParse(Item(entry, name)?.Value,
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
