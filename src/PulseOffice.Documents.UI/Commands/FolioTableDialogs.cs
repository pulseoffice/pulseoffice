using System.Globalization;
using PulseOffice.Document.Tables;
using PulseOffice.Document.Borders;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing.Tables;
using PulseOffice.Localization;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Borders;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;

namespace PulseOffice.Documents.UI.Commands;

public sealed record CellSplit(int Parts, bool Horizontally);

public sealed record TablePropertiesChoice(
    string? Name,
    int HeaderRows,
    bool Repeat,
    BorderFrame BordersBefore,
    BorderFrame BordersAfter,
    bool ResetBorders,
    bool ChangeBackground,
    uint? Background,
    CellVerticalAlign Align)
{
    public TableAlignment Placement { get; init; }

    public PulseOffice.Foundation.Units.Twip Indent { get; init; }

    public CellTextDirection Direction { get; init; }

    public PulseOffice.Documents.Editing.Tables.TableWidthChoice? Width { get; init; }

    public TableTextFlow? Flow { get; init; }

    public IReadOnlyList<double>? ColumnPoints { get; init; }
}

public interface IFolioTableDialogs
{
    Task<CellSplit?> SplitAsync(CancellationToken ct);

    Task<bool?> SplitTableAsync(bool hasHeading, CancellationToken ct);

    Task<IReadOnlyList<TableSortKey>?> SortAsync(TableBlock table, TableCellRange range, CancellationToken ct);

    Task<string?> FormulaAsync(string? current, CancellationToken ct);

    Task<TextTableOptions?> TextToTableAsync(IReadOnlyList<string> sample, CancellationToken ct);

    Task<TextTableOptions?> TableToTextAsync(CancellationToken ct);

    Task<TablePropertiesChoice?> PropertiesAsync(TableSelection selection, TableCell cell, double textWidth, CancellationToken ct);
}

public sealed class FolioTableDialogs(
    IFolioForms forms, ITabbedForms tabbed, ITextCatalog texts, ITableGrid grid, ITableBorderFraming framing, IBorderEditors borders,
    IDialogService dialogs, ITableTextSampler sampler, PulseOffice.UI.Controls.Sorting.ISortLevelsDialog sortLevels, ITableSorter sorter, IIconCatalog? icons = null) : IFolioTableDialogs
{
    private readonly ColorFieldValue _colors = new();
    private readonly string[] _sortKinds = ["folio.table.sort.type.automatic", "folio.table.sort.type.text", "folio.table.sort.type.number", "folio.table.sort.type.date"];
    private readonly CellVerticalAlign[] _aligns = [CellVerticalAlign.Top, CellVerticalAlign.Middle, CellVerticalAlign.Bottom];

    private readonly CellTextDirection[] _directions = [CellTextDirection.Horizontal, CellTextDirection.TopToBottom, CellTextDirection.BottomToTop];
    private readonly TableAlignment[] _placements = [TableAlignment.Left, TableAlignment.Center, TableAlignment.Right];
    private readonly TableTextSeparator[] _separators = [TableTextSeparator.Tab, TableTextSeparator.Semicolon, TableTextSeparator.Paragraph, TableTextSeparator.Custom];

    public async Task<CellSplit?> SplitAsync(CancellationToken ct)
    {
        FormField[] fields =
        [
            new NumberField("parts", texts["folio.table.split.parts"], 2, 2, 32) { Integer = true },
            new ChoiceField("direction", texts["folio.table.split.direction"], [texts["folio.table.split.horizontal"], texts["folio.table.split.vertical"]], 1),
        ];
        if (await PreviewedAsync("command.folio.table.split.title", "folio.table.split.explanation", fields, SplitRows, _ => false, ct).ConfigureAwait(true) is not { } values) return null;
        return new CellSplit((int)Math.Round(values.Number("parts", 2)), values.Choice("direction", 2) == 0);
    }

    public async Task<bool?> SplitTableAsync(bool hasHeading, CancellationToken ct)
    {
        FormField[] fields = [new CheckField("heading", texts["folio.table.splitTable.heading"], hasHeading)];
        return await forms.AskAsync("command.folio.table.splitTable.title", "folio.table.splitTable.explanation", fields, ct).ConfigureAwait(true) is { } values
            ? values.Flag("heading")
            : null;
    }

    public async Task<IReadOnlyList<TableSortKey>?> SortAsync(TableBlock table, TableCellRange range, CancellationToken ct)
    {
        var columns = Enumerable.Range(range.Left, range.ColumnCount).Select(column => Column(table, column)).ToList();
        var letters = Enumerable.Range(range.Left, range.ColumnCount).Select(Letters).ToList();
        var choice = await sortLevels.AskAsync(new PulseOffice.UI.Controls.Sorting.SortLevelsRequest("command.folio.table.sort.title", columns, letters)
        {
            OffersHeaderChoice = false,
            OffersCase = false,
            ExplanationKey = "folio.table.sort.explanation",
            Initial = [new PulseOffice.UI.Controls.Sorting.SortLevel(0)],
            KeyTypes = [.. _sortKinds.Select(key => texts[key])],
        }, ct).ConfigureAwait(true);
        if (choice is null) return null;
        return [.. choice.Levels.Select(level => new TableSortKey(range.Left + level.Column, level.Descending, level.KeyType switch
        {
            1 => TableSortKind.Alphanumeric,
            2 => TableSortKind.Numeric,
            3 => TableSortKind.Date,
            _ => Detected(table, range, range.Left + level.Column),
        }))];
    }

    public async Task<string?> FormulaAsync(string? current, CancellationToken ct)
    {
        FormField[] fields = [new TextField("formula", texts["folio.table.formula.field"], current is null ? "=SUM(ABOVE)" : "=" + current, "=SUM(A1:A3)")];
        return await forms.AskAsync("command.folio.table.formula.title", "folio.table.formula.explanation", fields, ct, 520).ConfigureAwait(true) is { } values
            ? values.Text("formula")
            : null;
    }

    public async Task<TextTableOptions?> TextToTableAsync(IReadOnlyList<string> sample, CancellationToken ct)
    {
        FormField[] fields =
        [
            new ChoiceField("separator", texts["folio.table.convert.separator"], [.. _separators.Select(Separator)], 0),
            new TextField("custom", texts["folio.table.convert.custom"], ",") { ShownWhen = current => current.Choice("separator", _separators.Length) == _separators.Length - 1 },
            new CheckField("heading", texts["folio.table.convert.heading"], false),
        ];
        IReadOnlyList<IReadOnlyList<string>> Rows(IReadOnlyDictionary<string, object> current) =>
            sampler.Split(sample, _separators[current.Choice("separator", _separators.Length)], Custom(current.Text("custom")), 5);
        if (await PreviewedAsync("command.folio.table.textToTable.title", "folio.table.textToTable.explanation", fields, Rows, current => current.Flag("heading"), ct).ConfigureAwait(true) is not { } values) return null;
        return new TextTableOptions(_separators[values.Choice("separator", _separators.Length)], Custom(values.Text("custom")), values.Flag("heading"));
    }

    public async Task<TextTableOptions?> TableToTextAsync(CancellationToken ct)
    {
        FormField[] fields =
        [
            new ChoiceField("separator", texts["folio.table.convert.separator"], [.. _separators.Select(Separator)], 0),
            new TextField("custom", texts["folio.table.convert.custom"], ",") { ShownWhen = current => current.Choice("separator", _separators.Length) == _separators.Length - 1 },
        ];
        if (await forms.AskAsync("command.folio.table.toText.title", "folio.table.toText.explanation", fields, ct).ConfigureAwait(true) is not { } values) return null;
        return new TextTableOptions(_separators[values.Choice("separator", _separators.Length)], Custom(values.Text("custom")));
    }

    public async Task<TablePropertiesChoice?> PropertiesAsync(TableSelection selection, TableCell cell, double textWidth, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var table = selection.Table;
        var frame = framing.FrameOf(selection);
        var rowsBreak = table.Rows.All(row => row.AllowBreakAcrossPages);
        var columnCount = table.ColumnCount;
        FormTab[] tabs =
        [
            new(texts["folio.table.properties.table"], texts["folio.table.properties.table.explanation"],
            [
                new TextField("name", texts["folio.table.properties.name"], table.Name ?? string.Empty),
                new IconChoiceField("placement", texts["folio.table.properties.placement"],
                    [.. _placements.Select(placement => new IconChoice(placement.ToString(), $"folio.table.place{placement}", texts[$"folio.table.properties.place.{placement.ToString().ToLowerInvariant()}"]))], icons,
                    Math.Max(0, Array.IndexOf(_placements, table.Alignment))) { ShowLabels = true },
                new NumberField("indent", texts["folio.table.properties.indent"], Math.Round(table.Indent.ToCentimeters(), 2), -10, 50, 0.1) { Unit = "cm", ShownWhen = current => Placement(current) == TableAlignment.Left },
                new ChoiceField("widthMode", texts["folio.table.properties.widthMode"],
                    [texts["folio.table.properties.widthMode.fixed"], texts["folio.table.properties.widthMode.percent"], texts["folio.table.properties.widthMode.automatic"]],
                    table.AutoWidth ? 2 : table.WidthPercent is not null ? 1 : 0),
                new NumberField("width", texts["folio.table.properties.width"], Centimeters(table.Columns.Sum(column => column.ToPoints())), 0.5, 100, 0.1) { Unit = "cm", ShownWhen = current => current.Choice("widthMode", 3) == 0 },
                new NumberField("percent", texts["folio.table.properties.percent"], Math.Round(table.WidthPercent ?? 100, 1), 1, 1000, 1) { Unit = "%", ShownWhen = current => current.Choice("widthMode", 3) == 1 },
            ])
            {
                LivePreview = feed => PlacementPreview(feed, table, textWidth),
            },
            new(texts["folio.table.properties.flow"], texts["folio.table.properties.flow.explanation"],
            [
                new CheckField("pageBreak", texts["folio.table.properties.pageBreak"], table.PageBreakBefore),
                new CheckField("keepWithNext", texts["folio.table.properties.keepWithNext"], table.KeepWithNext),
                new CheckField("allowSplit", texts["folio.table.properties.allowSplit"], table.AllowSplit),
                new CheckField("allowRowBreak", texts["folio.table.properties.allowRowBreak"], rowsBreak),
                new NumberField("header", texts["folio.table.properties.headerRows"], table.HeaderRows, 0, table.Rows.Count) { Integer = true },
                new CheckField("repeat", texts["command.folio.table.headingRepeat.title"], table.RepeatHeaderRows),
            ])
            {
                LivePreview = feed => PlacementPreview(feed, table, textWidth),
            },
            new(texts["folio.table.properties.columns"], texts["folio.table.properties.columns.explanation"],
            [
                .. Enumerable.Range(0, columnCount).Select(column => (FormField)new NumberField(ColumnKey(column),
                    string.Format(CultureInfo.CurrentCulture, texts["folio.table.properties.column"], Letters(column)), Centimeters(table.Columns[column].ToPoints()), 0.1, 100, 0.1) { Unit = "cm" }),
            ])
            {
                LivePreview = feed => PlacementPreview(feed, table, textWidth),
            },
            new(texts["folio.table.properties.borders"], texts["folio.table.properties.borders.explanation"],
            [
                new BorderEditorField("borders", texts["folio.table.properties.borders"], borders, framing.Scope(selection), frame),
                new CheckField("reset", texts["folio.table.properties.resetBorders"], false),
            ]),
            new(texts["folio.table.properties.background"], texts["folio.table.properties.background.explanation"],
            [
                new CheckField("change", texts["folio.table.properties.changeBackground"], false),
                new ColorField("fill", texts["folio.table.properties.fill"], _colors.Hex(cell.Background)) { ShownWhen = current => current.Flag("change") },
                new IconChoiceField("align", texts["folio.table.properties.align"],
                    [.. _aligns.Select(align => new IconChoice(align.ToString(), $"folio.table.align{align}", texts[$"command.folio.table.align{align}.title"]))], icons,
                    Math.Max(0, Array.IndexOf(_aligns, cell.VerticalAlign))) { ShowLabels = true },
                new IconChoiceField("direction", texts["folio.table.properties.direction"],
                    [.. _directions.Select(direction => new IconChoice(direction.ToString(), $"folio.table.direction{direction}", texts[$"folio.table.properties.direction.{direction.ToString().ToLowerInvariant()}"]))], icons,
                    Math.Max(0, Array.IndexOf(_directions, cell.TextDirection))) { ShowLabels = true },
            ]),
        ];
        if (await tabbed.AskAsync("command.folio.table.properties.title", tabs, ct).ConfigureAwait(true) is not { } values) return null;
        var allowRowBreak = values.Flag("allowRowBreak");
        var columns = ColumnPoints(values, table);
        return new TablePropertiesChoice(
            values.Text("name"),
            (int)Math.Round(values.Number("header", table.HeaderRows)),
            values.Flag("repeat"),
            frame,
            values.TryGetValue("borders", out var chosen) && chosen is BorderFrame after ? after : frame,
            values.Flag("reset"),
            values.Flag("change"),
            _colors.Argb(values.Text("fill")),
            _aligns[values.Choice("align", _aligns.Length)])
        {
            Placement = Placement(values),
            Indent = PulseOffice.Foundation.Units.Twip.FromCentimeters(values.Number("indent", 0)),
            Direction = _directions[values.Choice("direction", _directions.Length)],
            Width = new PulseOffice.Documents.Editing.Tables.TableWidthChoice(
                (PulseOffice.Documents.Editing.Tables.TableWidthMode)values.Choice("widthMode", 3),
                PulseOffice.Foundation.Units.Twip.FromCentimeters(values.Number("width", 0)).ToPoints(),
                values.Number("percent", 100)),
            Flow = new TableTextFlow(values.Flag("pageBreak"), values.Flag("keepWithNext"), values.Flag("allowSplit"), allowRowBreak == rowsBreak ? null : allowRowBreak),
            ColumnPoints = columns.Zip(table.Columns).Any(pair => Math.Abs(pair.First - Centimeters(pair.Second.ToPoints()) * PointsPerCentimeter) > 0.5) ? columns : null,
        };
    }

    private const double PointsPerCentimeter = 72 / 2.54;

    private double Centimeters(double points) => Math.Round(points / PointsPerCentimeter, 2);

    private string ColumnKey(int column) => "column" + column.ToString(CultureInfo.InvariantCulture);

    private double[] ColumnPoints(IReadOnlyDictionary<string, object> values, TableBlock table) =>
        [.. Enumerable.Range(0, table.ColumnCount).Select(column =>
            values.ContainsKey(ColumnKey(column)) ? values.Number(ColumnKey(column), 0) * PointsPerCentimeter : Centimeters(table.Columns[column].ToPoints()) * PointsPerCentimeter)];

    private TableAlignment Placement(IReadOnlyDictionary<string, object> values) =>
        values.ContainsKey("placement") ? _placements[values.Choice("placement", _placements.Length)] : TableAlignment.Left;

    private TablePlacementPreview PlacementPreview(IFormValuesFeed feed, TableBlock table, double textWidth)
    {
        var preview = new TablePlacementPreview();
        void Refresh()
        {
            var values = feed.Current;
            var columns = ColumnPoints(values, table);
            var natural = columns.Sum();
            var width = !values.ContainsKey("widthMode") ? natural : values.Choice("widthMode", 3) switch
            {
                1 => textWidth * values.Number("percent", 100) / 100,
                2 => natural,
                _ => columns.Zip(table.Columns).Any(pair => Math.Abs(pair.First - Centimeters(pair.Second.ToPoints()) * PointsPerCentimeter) > 0.5)
                    ? natural
                    : values.Number("width", Centimeters(natural)) * PointsPerCentimeter,
            };
            var indent = values.ContainsKey("indent") ? values.Number("indent", 0) : table.Indent.ToCentimeters();
            preview.Sketch = new TablePlacementSketch(textWidth, width > 0 ? width : textWidth, columns.Length == 0 ? [1] : columns,
                values.ContainsKey("placement") ? Placement(values) : table.Alignment, PulseOffice.Foundation.Units.Twip.FromCentimeters(indent).ToPoints())
            {
                HeadingRows = values.ContainsKey("header") ? (int)Math.Round(values.Number("header", table.HeaderRows)) : table.HeaderRows,
            };
        }
        Refresh();
        feed.Changed += (_, _) => Refresh();
        return preview;
    }

    private IReadOnlyList<IReadOnlyList<string>> SplitRows(IReadOnlyDictionary<string, object> values)
    {
        var parts = Math.Clamp((int)Math.Round(values.Number("parts", 2)), 2, 32);
        return values.Choice("direction", 2) == 0
            ? [.. Enumerable.Range(0, parts).Select(_ => (IReadOnlyList<string>)[string.Empty])]
            : [[.. Enumerable.Repeat(string.Empty, parts)]];
    }

    private async Task<IReadOnlyDictionary<string, object>?> PreviewedAsync(string titleKey, string explanationKey, IReadOnlyList<FormField> fields,
        Func<IReadOnlyDictionary<string, object>, IReadOnlyList<IReadOnlyList<string>>> rows, Func<IReadOnlyDictionary<string, object>, bool> heading, CancellationToken ct)
    {
        var view = new FormPromptView(texts[explanationKey], fields, texts);
        var preview = new TableGridPreview();
        void Refresh()
        {
            var values = view.Values;
            preview.Rows = rows(values);
            preview.HeadingRow = heading(values);
        }
        Refresh();
        view.ValuesChanged += (_, _) => Refresh();
        view.Preview = preview;
        return await dialogs.ShowAsync<Dictionary<string, object>>(view, new DialogOptions { TitleKey = titleKey }, ct).ConfigureAwait(true);
    }

    private string Separator(TableTextSeparator separator) => texts[$"folio.table.convert.{separator.ToString().ToLowerInvariant()}"];

    private char Custom(string text) => string.IsNullOrEmpty(text) ? ',' : text[0];

    private string Column(TableBlock table, int column)
    {
        var letter = Letters(column);
        var heading = table.HeaderRows > 0 && !table.Cell(0, column).Covered ? grid.PlainText(table.Cell(0, column)).Trim() : string.Empty;
        var label = string.Format(CultureInfo.CurrentCulture, texts["folio.table.sort.column"], letter);
        return heading.Length == 0 ? label : $"{label} — {heading}";
    }

    private string Letters(int column)
    {
        var letters = new System.Text.StringBuilder();
        for (var value = column + 1; value > 0; value = (value - 1) / 26) letters.Insert(0, (char)('A' + (value - 1) % 26));
        return letters.ToString();
    }

    private TableSortKind Detected(TableBlock table, TableCellRange range, int column)
    {
        var values = Enumerable.Range(range.Top, range.RowCount).Select(row => table.Rows[row].Cells[column]).Where(cell => !cell.Covered)
            .Select(cell => grid.PlainText(cell).Trim()).Where(text => text.Length > 0).ToList();
        if (values.All(text => sorter.IsNumber(text, CultureInfo.CurrentCulture))) return TableSortKind.Numeric;
        return values.Count > 0 && values.All(text => sorter.IsDate(text, CultureInfo.CurrentCulture)) ? TableSortKind.Date : TableSortKind.Alphanumeric;
    }
}
