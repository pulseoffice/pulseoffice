using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI;

public interface IPivotPreviewer
{
    IReadOnlyList<IReadOnlyList<string>> Preview(IReadOnlyList<PivotField> fields, int rows, int columns);

    IReadOnlyList<string> Items(PivotField field);

    string ItemLabel(PivotField field, string key);

    bool IsNumeric(int column);

    bool IsFormulaValid(string formula);
}

public sealed class PivotPromptView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private const double PreviewHeight = 144;

    private readonly LedgerDialogKit _kit;
    private readonly IPivotPreviewer _previewer;
    private readonly PivotZonesEditor _editor;
    private readonly Grid _preview = new();
    private readonly Border _previewFrame;
    private readonly TextBlock _previewNote;
    private readonly TextBox _destination;

    public PivotPromptView(IReadOnlyList<string> columns, string suggestedSheet, LedgerDialogKit kit, IPivotPreviewer previewer, PivotDefinition? existing = null)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _previewer = previewer ?? throw new ArgumentNullException(nameof(previewer));
        Model = existing is null ? new PivotLayoutModel(columns) : new PivotLayoutModel(columns, existing);
        IsEditing = existing is not null;
        var metrics = kit.Metrics;

        _destination = new TextBox { Text = suggestedSheet, MinWidth = 160 };
        AutomationProperties.SetName(_destination, kit["pivot.destination"]);
        _previewNote = kit.Note();
        _previewFrame = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = _preview, BorderThickness = new Thickness(1), IsVisible = false }
            .Themed(Border.BackgroundProperty, Palette.Keys.Surface).Themed(Border.BorderBrushProperty, Palette.Keys.BorderStrong);

        _editor = new PivotZonesEditor(Model, kit, previewer, this, searchable: false);
        _editor.Fields.Width = 190;
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = metrics.SpacingLarge };
        body.Children.Add(_editor.Fields);
        var right = new StackPanel
        {
            Spacing = metrics.SpacingMedium,
            Children =
            {
                _editor.Zones,
                kit.Caption("pivot.preview"),
                new Panel { Height = PreviewHeight, ClipToBounds = true, Children = { _previewFrame, _previewNote } },
            },
        };
        Grid.SetColumn(right, 1);
        body.Children.Add(right);

        Settings = new PivotFieldSettingsPanel(Model, kit, previewer, IsEditing ? null : _destination);
        Content = new DialogScroller(
            new StackPanel { Spacing = metrics.SpacingMedium, Children = { kit.Help(IsEditing ? "pivot.editExplanation" : "pivot.explanation"), body, Settings } });

        Model.Changed += (_, _) => ShowPreview();

        Footer = new DialogFooter()
            .WithCancel(kit["pivot.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(kit[IsEditing ? "pivot.apply" : "pivot.confirm"], () => Completed?.Invoke(this, new PivotChoice(
                Model.Fields(),
                IsEditing || string.IsNullOrWhiteSpace(_destination.Text) ? suggestedSheet : _destination.Text!.Trim(),
                Model.Options)), out var confirm,
                primary: true);
        Confirm = confirm;
        ShowPreview();
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public double? PreferredWidth => 760;

    public PivotLayoutModel Model { get; }

    public bool IsEditing { get; }

    public PivotFieldSettingsPanel Settings { get; }

    public Button Confirm { get; }

    public IReadOnlyList<CheckBox> FieldBoxes => _editor.FieldBoxes;

    public Border ZoneFrame(PivotArea area) => _editor.ZoneFrame(area);

    public int PreviewCells => _preview.Children.Count;

    public string PreviewNote => _previewNote.Text ?? string.Empty;

    public void Drop(int column, Point point) => _editor.Drop(column, point);

    private void ShowPreview()
    {
        var fields = Model.Fields();
        _preview.Children.Clear();
        _preview.RowDefinitions.Clear();
        _preview.ColumnDefinitions.Clear();
        var hasValues = fields.Any(field => field.Area == PivotArea.Value);
        Confirm.IsEnabled = hasValues;
        _previewNote.Text = hasValues ? string.Empty : _kit["pivot.needValue"];
        _previewNote.IsVisible = !hasValues;
        _previewFrame.IsVisible = false;
        if (!hasValues) return;

        var grid = _previewer.Preview(fields, 7, 5);
        if (grid.Count == 0) return;
        _previewFrame.IsVisible = true;
        foreach (var _ in grid) _preview.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var c = 0; c < grid.Max(row => row.Count); c++) _preview.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        for (var r = 0; r < grid.Count; r++)
            for (var c = 0; c < grid[r].Count; c++)
            {
                var text = new TextBlock { Text = grid[r][c], FontSize = _kit.Metrics.FontSizeSmall, FontWeight = r == 0 || c == 0 ? FontWeight.SemiBold : FontWeight.Normal, MaxWidth = 130, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = c == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right }
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
                var cell = new Border
                {
                    MinWidth = 54,
                    Padding = new Thickness(4, 1),
                    BorderThickness = new Thickness(0, 0, 1, 1),
                    Child = text,
                }.Themed(Border.BorderBrushProperty, Palette.Keys.Border)
                 .Themed(Border.BackgroundProperty, r == 0 ? "PulseAccentSubtle" : Palette.Keys.Surface);
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                _preview.Children.Add(cell);
            }
    }
}

public sealed class SourcePivotPreviewer(IPivotEngine engine, IPivotSource source, PivotLabels labels, IPivotFormulas? formulas = null) : IPivotPreviewer
{
    private readonly PivotItemCells _cells = new();
    private readonly IPivotFormulas _formulas = formulas ?? new PivotFormulas(new Engine.Parsing.FormulaParser());

    public bool IsFormulaValid(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var compiled = _formulas.Compile(formula, source.Headers);
        return compiled.IsValid && compiled.Columns.Count > 0;
    }

    public string ItemLabel(PivotField field, string key)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(key);
        return _cells.Display(key, field, labels);
    }

    public bool IsNumeric(int column)
    {
        var numbers = 0;
        var rows = Math.Min(source.RowCount, 20);
        for (var row = 0; row < rows; row++)
            if (source.ValueAt(row, column).Kind == Values.ValueKind.Number) numbers++;
        return rows > 0 && numbers * 2 > rows;
    }

    public IReadOnlyList<IReadOnlyList<string>> Preview(IReadOnlyList<PivotField> fields, int rows, int columns)
    {
        var table = engine.Build(new PivotDefinition
        {
            Id = "preview",
            Name = "preview",
            SourceSheet = string.Empty,
            SourceRange = default,
            DestinationSheet = string.Empty,
            Destination = Addressing.CellAddress.First,
            Fields = fields,
        }, source);
        if (table.IsEmpty) return [];
        var rowFields = fields.Where(field => field.Area == PivotArea.Row).OrderBy(field => field.AreaOrder).ToList();
        var columnFields = fields.Where(field => field.Area == PivotArea.Column).OrderBy(field => field.AreaOrder).ToList();

        var result = new List<IReadOnlyList<string>>
        {
            (List<string>)[string.Empty, .. table.Columns.Take(columns - 1).Select(column => fields.Any(field => field.Area == PivotArea.Column) ? Header(column, columnFields) : column.Field.Label)],
        };
        for (var row = 0; row < Math.Min(table.Rows.Count, rows - 1); row++)
            result.Add((List<string>)[new string(' ', table.Rows[row].Depth * 2) + Label(table.Rows[row], rowFields),
                .. Enumerable.Range(0, Math.Min(table.Columns.Count, columns - 1)).Select(column => Written(table.Value(row, column), table.Columns[column].Field))]);
        return result;
    }

    private string Written(Values.CellValue value, PivotField field)
    {
        if (value.Kind != Values.ValueKind.Number) return value.ToString();
        var number = value.AsNumber();
        var format = field.NumberFormat is { Length: > 0 } code && code.Contains('%', StringComparison.Ordinal) ? "0.##%"
            : Math.Abs(number) is > 0 and < 0.01 ? "G4"
            : "#,0.##";
        return number.ToString(format, System.Globalization.CultureInfo.CurrentCulture);
    }

    public IReadOnlyList<string> Items(PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var probe = field with
        {
            Area = PivotArea.Row, AreaOrder = 0, ExcludedValues = [], TopFilter = null, SortByValue = null,
            SortDescending = false, ShowSubtotals = false,
        };
        var table = engine.Build(new PivotDefinition
        {
            Id = "items",
            Name = "items",
            SourceSheet = string.Empty,
            SourceRange = default,
            DestinationSheet = string.Empty,
            Destination = Addressing.CellAddress.First,
            Fields = [probe, new PivotField { SourceName = field.SourceName, SourceColumnIndex = field.SourceColumnIndex, Area = PivotArea.Value, Aggregation = PivotAggregation.Count }],
        }, source);
        return [.. table.Rows.Where(row => row.Kind == PivotNodeKind.Item).Select(row => row.Label).Distinct(StringComparer.Ordinal)];
    }

    private string Header(PivotColumn column, IReadOnlyList<PivotField> columnFields) =>
        column.Node.Kind == PivotNodeKind.Item
            ? string.Join(" · ", column.Node.Path.Select((part, level) => Shown(part, level, columnFields)).Append(column.Field.Label).Where(part => part.Length > 0))
            : Label(column.Node, columnFields);

    private string Label(PivotNode node, IReadOnlyList<PivotField> axis) => node.Kind switch
    {
        PivotNodeKind.GrandTotal => labels.GrandTotal,
        PivotNodeKind.Subtotal => string.Format(System.Globalization.CultureInfo.CurrentCulture, labels.SubtotalFormat, Shown(node.Label, node.Depth, axis)),
        _ => Shown(node.Label, node.Depth, axis),
    };

    private string Shown(string key, int level, IReadOnlyList<PivotField> axis) =>
        level < axis.Count ? _cells.Display(key, axis[level], labels) : key;
}
