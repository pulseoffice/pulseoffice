using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class QueueBlockL2PivotTests
{
    private static readonly IPivotEngine Engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(),
        new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private static readonly PivotLabels Labels = new("Grand total", "{0} total", "(blank)") { Culture = CultureInfo.InvariantCulture };

    private static Workbook Data()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        object[][] rows =
        [
            ["Region", "City", "Amount"],
            ["North", "Oslo", 10.0],
            ["North", "Bergen", 30.0],
            ["South", "Rome", 20.0],
            ["West", "Lima", 5.0],
        ];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < 3; c++)
                sheet.SetValue(new CellAddress(r, c), rows[r][c] is double number ? CellValue.Number(number) : CellValue.Text((string)rows[r][c]));
        return workbook;
    }

    private static PivotField Region(PivotArea area = PivotArea.Row, int order = 0) => new() { SourceName = "Region", SourceColumnIndex = 0, Area = area, AreaOrder = order };

    private static PivotField City(int order = 1) => new() { SourceName = "City", SourceColumnIndex = 1, Area = PivotArea.Row, AreaOrder = order };

    private static readonly PivotField Amount = new() { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value };

    private static PivotDefinition Pivot(Workbook workbook, PivotLayout layout, params PivotField[] fields) => new()
    {
        Id = "p", Name = "P", SourceSheet = workbook.Sheets[0].Name,
        SourceRange = new CellRange(CellAddress.First, new CellAddress(4, 2)),
        DestinationSheet = "Out", Destination = CellAddress.First, Layout = layout, Fields = fields,
    };

    private static Worksheet Render(Workbook workbook, PivotDefinition pivot)
    {
        Assert.True(new PivotCoordinator(Engine, new PivotRenderer()).Apply(workbook, pivot, Labels).Succeeded);
        return workbook.FindSheet("Out")!;
    }

    private static string Text(Worksheet sheet, int row, int column) => sheet.GetValue(new CellAddress(row, column)).ToString();

    [Fact]
    public void Filter_fields_get_page_rows_above_the_table_and_the_output_covers_them()
    {
        var workbook = Data();
        var filtered = Region(PivotArea.Filter) with { ExcludedValues = ["South", "West"] };
        var sheet = Render(workbook, Pivot(workbook, PivotLayout.Compact, filtered, City(0), Amount));

        Assert.Equal(("Region", "North"), (Text(sheet, 0, 0), Text(sheet, 0, 1)));
        Assert.Equal("Row Labels", Text(sheet, 2, 0));
        Assert.Equal(CellAddress.First, workbook.Pivots.Single().OutputRange!.Value.Start);

        var all = Render(workbook, workbook.Pivots.Single() with { Fields = [Region(PivotArea.Filter), City(0), Amount] });
        Assert.Equal("(All)", Text(all, 0, 1));
    }

    [Fact]
    public void Compact_layout_keeps_one_label_column_and_tabular_puts_parents_on_the_first_child_row()
    {
        var workbook = Data();
        var compact = Render(workbook, Pivot(workbook, PivotLayout.Compact, Region(), City(), Amount));
        Assert.Equal("Row Labels", Text(compact, 0, 0));
        Assert.Equal("Amount", Text(compact, 0, 1));

        var tabular = Render(workbook, workbook.Pivots.Single() with { Layout = PivotLayout.Tabular });
        Assert.Equal(("North", "Bergen"), (Text(tabular, 1, 0), Text(tabular, 1, 1)));
        Assert.Equal("Oslo", Text(tabular, 2, 1));
        Assert.Equal("North total", Text(tabular, 3, 0));
    }

    [Fact]
    public void Blank_lines_follow_each_outer_item()
    {
        var workbook = Data();
        var sheet = Render(workbook, Pivot(workbook, PivotLayout.Outline, Region(), City(), Amount) with { InsertBlankRows = true });
        var firstSouth = Enumerable.Range(0, 20).First(row => Text(sheet, row, 0) == "South");
        Assert.True(sheet.GetValue(new CellAddress(firstSouth - 1, 0)).IsEmpty && sheet.GetValue(new CellAddress(firstSouth - 1, 2)).IsEmpty);
    }

    [Fact]
    public void Label_and_value_filters_and_manual_groups_shape_the_items()
    {
        var workbook = Data();
        var byLabel = Engine.Build(Pivot(workbook, PivotLayout.Compact, Region() with { LabelFilter = new PivotLabelFilter(PivotLabelFilterKind.NotBeginsWith, "n") }, Amount),
            new RangePivotSource(workbook.Sheets[0], new CellRange(CellAddress.First, new CellAddress(4, 2))));
        Assert.Equal(["South", "West"], byLabel.Rows.Where(row => row.Kind == PivotNodeKind.Item).Select(row => row.Label));
        Assert.Equal(25, byLabel.Value(byLabel.Rows.Count - 1, 0).AsNumber());

        var byValue = Engine.Build(Pivot(workbook, PivotLayout.Compact, Region() with { ValueFilter = new PivotValueFilter(PivotValueFilterKind.Between, 0, 10, 30) }, Amount),
            new RangePivotSource(workbook.Sheets[0], new CellRange(CellAddress.First, new CellAddress(4, 2))));
        Assert.Equal(["South"], byValue.Rows.Where(row => row.Kind == PivotNodeKind.Item).Select(row => row.Label));

        var grouped = Engine.Build(Pivot(workbook, PivotLayout.Compact, Region() with { ManualGroups = [new PivotItemGroup("Cold", ["North", "West"])] }, Amount),
            new RangePivotSource(workbook.Sheets[0], new CellRange(CellAddress.First, new CellAddress(4, 2))));
        Assert.Equal(["Cold", "South"], grouped.Rows.Where(row => row.Kind == PivotNodeKind.Item).Select(row => row.Label));
        Assert.Equal(45, grouped.Value(0, 0).AsNumber());
    }

    [Fact]
    public void Grouping_selected_pivot_rows_adds_a_manual_group_and_ungrouping_removes_it()
    {
        var workbook = Data();
        Render(workbook, Pivot(workbook, PivotLayout.Compact, Region(), Amount));
        var grouping = new PivotItemGrouping(Engine, new PivotCoordinator(Engine, new PivotRenderer()));

        Assert.Equal(PivotGroupingOutcome.Grouped, grouping.Group(workbook, "Out", [new CellRange(new CellAddress(1, 0), new CellAddress(2, 0))], Labels, "Group"));
        var group = Assert.Single(workbook.Pivots.Single().Fields[0].ManualGroups);
        Assert.Equal("Group1", group.Name);
        Assert.Equal(["North", "South"], group.Items);
        Assert.Equal("Group1", Text(workbook.FindSheet("Out")!, 1, 0));

        Assert.Equal(PivotGroupingOutcome.Ungrouped, grouping.Ungroup(workbook, "Out", [new CellRange(new CellAddress(1, 0), new CellAddress(1, 0))], Labels));
        Assert.Empty(workbook.Pivots.Single().Fields[0].ManualGroups);
        Assert.Equal(PivotGroupingOutcome.NotInPivot, grouping.Group(workbook, "Out", [new CellRange(new CellAddress(30, 0), new CellAddress(30, 0))], Labels, "Group"));
    }

    [Fact]
    public void Values_take_the_number_format_of_the_source_column()
    {
        var workbook = Data();
        var currency = workbook.NumberFormats.Register("#,##0.00 \"€\"");
        var styled = workbook.Styles.Intern(CellStyle.Default with { NumberFormatId = currency });
        for (var row = 1; row <= workbook.Sheets[0].LastUsedRow; row++) workbook.Sheets[0].SetStyle(new CellAddress(row, 2), styled);

        var sheet = Render(workbook, Pivot(workbook, PivotLayout.Compact, Region(), Amount));
        Assert.Equal(currency, workbook.Styles.Get(sheet.StyleIdAt(new CellAddress(1, 1))).NumberFormatId);
    }

    [Fact]
    public void Getpivotdata_reads_a_filter_field_item_by_its_displayed_text()
    {
        var workbook = Data();
        Render(workbook, Pivot(workbook, PivotLayout.Compact, Region(PivotArea.Filter), City(0), Amount));
        var lookup = new PivotDataLookup(workbook, Engine, Labels);
        var sheet = workbook.Sheets.ToList().FindIndex(candidate => candidate.Name == "Out");

        Assert.Equal(40, lookup.Lookup(sheet, new CellAddress(3, 1), "Amount", [("Region", "north")])!.Value.AsNumber());
    }
}
