using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed record TableCellPadding(double Left, double Right, double Top, double Bottom);

public sealed record TableFormatValues
{
    public double? RowHeight { get; init; }

    public bool? RowHeightAtLeast { get; init; }

    public double? ColumnWidth { get; init; }

    public TableCellPadding? Padding { get; init; }

    public int? Direction { get; init; }

    public IReadOnlyList<string> DirectionKeys { get; init; } = [];
}

public interface ITableFormatTarget : IFormatTarget
{
    TableFormatValues Table { get; }

    void ChangeTable(string field, TableFormatValues values);

    void Insert(bool rows, int count, bool after);
}

public sealed class TableFormatSections(ITextCatalog texts, InterfaceDensity density = InterfaceDensity.Compact, IFormatFields? fields = null, IDialogParts? parts = null) : IFormatSectionProvider
{
    public const string SizeKey = "table";
    public const string InsertKey = "tableInsert";
    public const double MaximumCentimetres = 100;
    public const double MaximumPadding = 144;

    private readonly IFormatFields _fields = fields ?? new FormatFields(texts, DesignTokens.For(density));
    private readonly IDialogParts _parts = parts ?? new DialogParts(DesignTokens.For(density), null);
    private readonly DesignTokens.Metrics _metrics = DesignTokens.For(density);

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target is not ITableFormatTarget table) yield break;
        yield return new FormatSection(SizeKey, () => Size(table));
        yield return new FormatSection(InsertKey, () => Insertion(table));
    }

    private Control Size(ITableFormatTarget target)
    {
        var panel = _fields.Section();
        var values = target.Table;
        void Set(string field, Func<TableFormatValues, TableFormatValues> change) => target.ChangeTable(field, change(target.Table));

        if (values.RowHeight is { } height)
            panel.Children.Add(_fields.Number("format.table.rowHeight", Math.Round(height, 2), 0.05, MaximumCentimetres,
                value => Set("rowHeight", current => current with { RowHeight = value }), "cm"));
        if (values.RowHeightAtLeast is { } atLeast)
            panel.Children.Add(_fields.Check("format.table.rowHeightAtLeast", atLeast, value => Set("rowHeightAtLeast", current => current with { RowHeightAtLeast = value })));
        if (values.ColumnWidth is { } width)
            panel.Children.Add(_fields.Number("format.table.columnWidth", Math.Round(width, 2), 0.1, MaximumCentimetres,
                value => Set("columnWidth", current => current with { ColumnWidth = value }), "cm"));
        if (values.Padding is { } padding)
        {
            void Side(string field, double current, Func<TableCellPadding, double, TableCellPadding> change) =>
                panel.Children.Add(_fields.Number($"format.table.padding.{field}", Math.Round(current, 1), 0, MaximumPadding,
                    value => Set($"padding.{field}", now => now with { Padding = change(now.Padding ?? padding, value) }), "pt"));
            Side("left", padding.Left, (now, value) => now with { Left = value });
            Side("right", padding.Right, (now, value) => now with { Right = value });
            Side("top", padding.Top, (now, value) => now with { Top = value });
            Side("bottom", padding.Bottom, (now, value) => now with { Bottom = value });
        }
        if (values.Direction is { } direction && values.DirectionKeys.Count > 0)
            panel.Children.Add(_fields.Choice("format.table.direction", values.DirectionKeys, direction, index => Set("direction", current => current with { Direction = index })));
        return panel;
    }

    private Control Insertion(ITableFormatTarget target)
    {
        var panel = _fields.Section();
        var count = 1;
        panel.Children.Add(_fields.Number("format.table.insertCount", 1, 1, 99, value => count = Math.Clamp((int)Math.Round(value), 1, 99)));
        panel.Children.Add(Pair(
            _parts.Framed(texts["format.table.rowsAbove"], () => target.Insert(true, count, false)),
            _parts.Framed(texts["format.table.rowsBelow"], () => target.Insert(true, count, true))));
        panel.Children.Add(Pair(
            _parts.Framed(texts["format.table.columnsBefore"], () => target.Insert(false, count, false)),
            _parts.Framed(texts["format.table.columnsAfter"], () => target.Insert(false, count, true))));
        return panel;
    }

    private StackPanel Pair(Button first, Button second)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = _metrics.SpacingSmall };
        row.Children.Add(first);
        row.Children.Add(second);
        return row;
    }
}
