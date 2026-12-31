using System.Text.Json.Nodes;
using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Forms;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class ObjectsFacade(
    ISheetScriptDispatcher dispatcher,
    IActiveSheetContext context,
    IScriptSheetEdits edits,
    IScriptReferences references,
    IScriptProtection protection,
    IScriptColors colors,
    IScriptModelDescription description,
    IChartDataExtractor charts,
    IFormControlCatalog controls,
    PulseOffice.UI.Controls.Forms.IFormControlNaming naming,
    IScriptInsertableFiles files,
    PulseOffice.UI.Controls.Objects.IRasterImageFiles images,
    PulseOffice.Drawing.Assets.IImageExtents extents,
    IObjectOrdering? ordering = null) : ScriptFacade(dispatcher)
{
    private readonly IObjectOrdering _ordering = ordering ?? new ObjectOrdering();

    public string List() => Read(() =>
    {
        if (context.Workbook is not { } workbook) return "[]";
        var list = new JsonArray();
        foreach (var placed in _ordering.Drawn(workbook.Sheets[context.SheetIndex]))
        {
            var node = new JsonObject
            {
                ["Id"] = placed.Id,
                ["Kind"] = placed.Content.Kind.ToString(),
                ["Type"] = placed.Content.GetType().Name,
                ["Name"] = placed.Content.Name,
                ["Anchor"] = placed.Anchor.ToA1(),
                ["WidthMm"] = Millimetres(placed.Size.Width),
                ["HeightMm"] = Millimetres(placed.Size.Height),
                ["Anchoring"] = placed.Anchoring.ToString(),
            };
            if (placed.Content is ChartDefinition chart)
            {
                node["ChartType"] = chart.Type.ToString();
                node["ChartTitle"] = chart.ChartTitle;
                node["SeriesCount"] = SeriesCount(workbook, chart);
            }
            if (placed.Content is ShapeObject shape)
            {
                node["ShapeKind"] = shape.Shape.ToString();
                node["Text"] = shape.Text;
            }
            list.Add(node);
        }
        return list.ToJsonString();
    });

    public string Describe(string id) => Read(() =>
    {
        if (context.Workbook is not { } workbook) return "null";
        var placed = Find(workbook, id);
        var node = description.Describe(placed) as JsonObject ?? [];
        if (placed.Content is ChartDefinition chart)
        {
            try
            {
                node["Data"] = description.Describe(charts.Extract(workbook, chart));
            }
            catch (Exception failure) when (failure is ArgumentException or InvalidOperationException or FormatException)
            {
                node["Data"] = "unreadable: " + failure.Message;
            }
        }
        return node.ToJsonString();
    });

    public bool Move(string id, string anchor) => Change(id, "MoveObject", placed => placed with { Anchor = references.Address(anchor), OffsetX = Twip.Zero, OffsetY = Twip.Zero });

    public bool Resize(string id, double widthMm, double heightMm) => Change(id, "ResizeObject", placed => placed with
    {
        Size = new DocumentSize(Twip.FromMillimeters(Positive(widthMm, nameof(widthMm))), Twip.FromMillimeters(Positive(heightMm, nameof(heightMm)))),
    });

    public bool Rename(string id, string name) => Change(id, "RenameObject", placed => placed with
    {
        Content = placed.Content with { Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim() },
    });

    public bool SetChartType(string id, string kind) => Chart(id, "SetChartType", chart => chart with { Type = Parse<ChartType>(kind, nameof(kind)) });

    public bool SetChartTitle(string id, string title) => Chart(id, "SetChartTitle", chart => chart with { ChartTitle = Optional(title) });

    public bool SetAxisTitles(string id, string categoryTitle, string valueTitle) => Chart(id, "SetAxisTitles", chart => chart with
    {
        CategoryAxisTitle = Optional(categoryTitle),
        ValueAxisTitle = Optional(valueTitle),
    });

    public bool SetLegend(string id, string position) => Chart(id, "SetLegend", chart => chart with { Legend = Parse<LegendPosition>(position, nameof(position)) });

    public bool SetDataLabels(string id, bool on) => Chart(id, "SetDataLabels", chart => chart with { ShowDataLabels = on });

    public bool SetGridLines(string id, bool on) => Chart(id, "SetChartGridLines", chart => chart with { ShowGridLines = on });

    public bool SetChartSource(string id, string reference) => Chart(id, "SetChartSource", chart =>
    {
        var range = references.Range(reference);
        return chart with { SourceRange = range.ToString(), SourceSheet = context.Workbook!.Sheets[context.SheetIndex].Name, SeriesSources = null, InlineData = null };
    });

    public bool SetShapeText(string id, string text) => Shape(id, "SetShapeText", shape => shape with
    {
        Text = string.IsNullOrEmpty(text) ? null : text,
        Runs = null,
        Lists = null,
        Directions = null,
        Alignments = null,
    });

    public bool SetShapeFill(string id, string hex) => Shape(id, "SetShapeFill", shape => shape with
    {
        Style = shape.Style.Filled(string.IsNullOrEmpty(hex) ? ShapeFill.None : shape.Style.Fill with { Kind = ShapeFillKind.Solid, ColorHex = colors.Hex(hex) }),
    });

    public bool SetShapeLine(string id, string hex, double widthPt) => Shape(id, "SetShapeLine", shape => shape with
    {
        Style = shape.Style with
        {
            Line = shape.Style.Line with { ColorHex = colors.Hex(hex), Width = Twip.FromPoints(widthPt is >= 0 and <= 100 ? widthPt : throw new ArgumentOutOfRangeException(nameof(widthPt), widthPt, "Give a width from 0 to 100 points.")) },
        },
    });

    public bool SetShapeRotation(string id, double degrees) => Shape(id, "SetShapeRotation", shape => shape with
    {
        RotationDegrees = double.IsFinite(degrees) ? ((degrees % 360) + 360) % 360 : throw new ArgumentException("The angle is not a number.", nameof(degrees)),
    });

    public bool Remove(string id) => Write(() => edits.Record("RemoveObject", () =>
    {
        protection.Permitted(sheetProtection => sheetProtection.AllowEditObjects, "removing objects");
        if (context.Workbook is not { } workbook) return false;
        var sheet = workbook.Sheets[context.SheetIndex];
        var removed = sheet.Objects.RemoveAll(placed => placed.Id == id) > 0;
        if (removed) context.RequestRefresh();
        return removed;
    }, done => done));

    public string InsertImage(string path, string anchor)
    {
        var file = files.Image(path);
        var at = references.Address(anchor);
        var pixels = images.PixelSize(file.Data)
            ?? throw new ArgumentException($"'{file.Path}' is not an image that can be read.", nameof(path));
        return Write(() => edits.Record("InsertImage", () =>
        {
            protection.Permitted(sheetProtection => sheetProtection.AllowEditObjects, "inserting images");
            var workbook = context.Workbook ?? throw new InvalidOperationException("No Ledger workbook is active, so nothing was added: activate the workbook and try again.");
            var sheet = workbook.Sheets[context.SheetIndex];
            var largest = new Twip(PulseOffice.Exchange.ExchangeContentGuard.MaximumExtent);
            var image = new PulseOffice.Drawing.Assets.RasterImageObject
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = Path.GetFileNameWithoutExtension(file.Name),
                Data = file.Data,
                MediaType = images.MediaTypeOf(file.Name),
                PixelWidth = pixels.Width,
                PixelHeight = pixels.Height,
            };
            var size = extents.Natural(pixels.Width, pixels.Height, new PulseOffice.Drawing.Assets.ImageBounds(new DocumentSize(largest, largest), default));
            sheet.Objects.Add(new PlacedObject { Id = image.Id, Content = image, Anchor = at, Size = size, ZOrder = _ordering.NextOrder(sheet) });
            context.RequestRefresh();
            return image.Id;
        }, identifier => identifier.Length > 0));
    }

    public string InsertMedia(string path, string anchor)
    {
        var file = files.Media(path);
        var at = references.Address(anchor);
        return Write(() => edits.Record("InsertMedia", () =>
        {
            protection.Permitted(sheetProtection => sheetProtection.AllowEditObjects, "inserting media");
            var workbook = context.Workbook ?? throw new InvalidOperationException("No Ledger workbook is active, so nothing was added: activate the workbook and try again.");
            var sheet = workbook.Sheets[context.SheetIndex];
            var media = new PackagedObject
            {
                Id = Guid.NewGuid().ToString("N"),
                Packaged = PackagedObjectKind.Media,
                FileName = file.Name,
                MediaType = PulseOffice.UI.Controls.Objects.MediaTypes.Of(file.Name),
                Data = file.Data,
            };
            var size = new DocumentSize(Twip.FromCentimeters(8), Twip.FromCentimeters(4.5));
            sheet.Objects.Add(new PlacedObject { Id = media.Id, Content = media, Anchor = at, Size = size, ZOrder = _ordering.NextOrder(sheet) });
            context.RequestRefresh();
            return media.Id;
        }, identifier => identifier.Length > 0));
    }

    public string AddControl(string kind, string anchor) => Write(() => edits.Record("AddControl", () =>
    {
        var at = references.Address(anchor);
        var controlKind = Parse<FormControlKind>(kind, nameof(kind));
        protection.Permitted(sheetProtection => sheetProtection.AllowEditObjects, "adding form controls");
        var workbook = context.Workbook ?? throw new InvalidOperationException("No Ledger workbook is active, so nothing was added: activate the workbook and try again.");
        var sheet = workbook.Sheets[context.SheetIndex];
        var descriptor = controls.Describe(controlKind);
        var name = naming.NextName(controlKind, sheet.Objects.Select(placed => placed.Content).OfType<FormControlObject>().Select(control => control.Properties.Name));
        var control = new FormControlObject
        {
            Id = Guid.NewGuid().ToString("N"),
            ControlKind = controlKind,
            NaturalSize = descriptor.DefaultSize,
            Properties = controls.Create(controlKind, name),
        };
        sheet.Objects.Add(new PlacedObject { Id = control.Id, Content = control, Anchor = at, Size = descriptor.DefaultSize });
        context.RequestRefresh();
        return control.Id;
    }, identifier => identifier.Length > 0));

    public bool SetControlLabel(string id, string label) => Control(id, "SetControlLabel", (_, properties) =>
        properties with { Label = string.IsNullOrEmpty(label) ? null : label });

    public bool SetControlLink(string id, string linkedCell, string sourceRange) => Control(id, "SetControlLink", (_, properties) =>
        properties with { LinkedCell = Linked(linkedCell, single: true, nameof(linkedCell)), SourceRange = Linked(sourceRange, single: false, nameof(sourceRange)) });

    public bool SetControlItems(string id, string[] items) => Control(id, "SetControlItems", (control, properties) =>
        control.ControlKind is FormControlKind.ListBox or FormControlKind.ComboBox
            ? properties with { Items = [.. items ?? []], Value = properties.Value with { SelectedIndices = [] } }
            : throw new ArgumentException($"The control '{id}' is a {control.ControlKind}: only list boxes and combo boxes have items.", nameof(id)));

    public bool SetControlValue(string id, string value) => Control(id, "SetControlValue", (control, properties) =>
    {
        if (properties.Range is { } range)
            return double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
                ? properties with { Value = properties.Value with { Number = range.Clamp(number) } }
                : throw new ArgumentException($"The control '{id}' holds a number: '{value}' is not one.", nameof(value));
        if (control.ControlKind == FormControlKind.ListBox)
        {
            var index = properties.Items.ToList().IndexOf(value);
            return index >= 0
                ? properties with { Value = properties.Value with { SelectedIndices = [index] } }
                : throw new ArgumentException($"'{value}' is not an item of the list: its items are {string.Join(", ", properties.Items)}.", nameof(value));
        }
        return properties with { Value = properties.Value with { Text = value } };
    });

    public bool SetControlChecked(string id, string state) => Control(id, "SetControlChecked", (control, properties) =>
    {
        if (control.ControlKind is not (FormControlKind.CheckBox or FormControlKind.OptionButton))
            throw new ArgumentException($"The control '{id}' is a {control.ControlKind}: only check boxes and option buttons can be checked.", nameof(id));
        var checkState = Parse<CheckState>(state, nameof(state));
        if (checkState == CheckState.Indeterminate && !properties.TriState)
            throw new ArgumentException("This check box has two states: use Checked or Unchecked.", nameof(state));
        return properties with { Value = properties.Value with { Checked = checkState } };
    });

    public bool SetControlEnabled(string id, bool enabled) => Control(id, "SetControlEnabled", (_, properties) => properties with { Enabled = enabled });

    public bool SetBounds(string id, string anchor, double widthMm, double heightMm) => Change(id, "SetObjectBounds", placed => placed with
    {
        Anchor = references.Address(anchor),
        OffsetX = Twip.Zero,
        OffsetY = Twip.Zero,
        Size = new DocumentSize(Twip.FromMillimeters(Positive(widthMm, nameof(widthMm))), Twip.FromMillimeters(Positive(heightMm, nameof(heightMm)))),
    });

    private bool Control(string id, string label, Func<FormControlObject, FormControlProperties, FormControlProperties> change) => Change(id, label, placed => placed.Content is FormControlObject control
        ? placed with { Content = control with { Properties = change(control, control.Properties) } }
        : throw new ArgumentException($"The object '{id}' is not a form control.", nameof(id)));

    private string? Linked(string? reference, bool single, string parameter)
    {
        if (string.IsNullOrWhiteSpace(reference)) return null;
        var text = reference.Trim();
        var local = text[(text.LastIndexOfAny(['.', '!']) + 1)..];
        var valid = single ? CellAddress.TryParseA1(local, out _) : CellRange.TryParseA1(local, out _);
        return valid ? new SheetReferenceText().Stored(text) : throw new ArgumentException($"'{reference}' is not a {(single ? "cell" : "range")} reference.", parameter);
    }

    private bool Chart(string id, string label, Func<ChartDefinition, ChartDefinition> change) => Change(id, label, placed => placed.Content is ChartDefinition chart
        ? placed with { Content = change(chart) }
        : throw new ArgumentException($"The object '{id}' is not a chart.", nameof(id)));

    private bool Shape(string id, string label, Func<ShapeObject, ShapeObject> change) => Change(id, label, placed => placed.Content is ShapeObject shape
        ? placed with { Content = change(shape) }
        : throw new ArgumentException($"The object '{id}' is not a shape.", nameof(id)));

    private bool Change(string id, string label, Func<PlacedObject, PlacedObject> change) => Write(() => edits.Record(label, () =>
    {
        protection.Permitted(sheetProtection => sheetProtection.AllowEditObjects, "editing objects");
        if (context.Workbook is not { } workbook) return false;
        var sheet = workbook.Sheets[context.SheetIndex];
        var placed = Find(workbook, id);
        var changed = change(placed);
        if (changed == placed) return false;
        sheet.Objects[sheet.Objects.IndexOf(placed)] = changed;
        context.RequestRefresh();
        return true;
    }, done => done));

    private PlacedObject Find(Workbook workbook, string id) =>
        workbook.Sheets[context.SheetIndex].Objects.FirstOrDefault(placed => placed.Id == id)
        ?? throw new ArgumentException($"There is no object '{id}' on this sheet: List() gives the identifiers.", nameof(id));

    private int? SeriesCount(Workbook workbook, ChartDefinition chart)
    {
        try
        {
            return charts.Extract(workbook, chart).Series.Count;
        }
        catch (Exception failure) when (failure is ArgumentException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private T Parse<T>(string text, string parameter) where T : struct, Enum =>
        Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"'{text}' is not valid: use one of {string.Join(", ", Enum.GetNames<T>())}.", parameter);

    private string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private double Positive(double millimetres, string parameter) =>
        millimetres is > 0 and <= 5000 ? millimetres : throw new ArgumentOutOfRangeException(parameter, millimetres, "Give a size from 0 to 5000 millimetres.");

    private double Millimetres(Twip length) => Math.Round(length.ToCentimeters() * 10, 2);
}
