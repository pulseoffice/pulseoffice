using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class PivotLevelsTests
{
    private readonly PivotLevels _levels = new();
    private readonly PivotLabels _labels = new("Total", "Total {0}") { Culture = System.Globalization.CultureInfo.InvariantCulture };

    private PivotEngine Engine() => new(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private (Workbook Book, PivotDefinition Pivot) Book(params (CellValue Item, double Amount)[] rows)
    {
        var book = new Workbook();
        var data = book.AddSheet("Data");
        data.SetValue(new CellAddress(0, 0), CellValue.Text("City"));
        data.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        for (var row = 0; row < rows.Length; row++)
        {
            data.SetValue(new CellAddress(row + 1, 0), rows[row].Item);
            data.SetValue(new CellAddress(row + 1, 1), CellValue.Number(rows[row].Amount));
        }
        return (book, new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = "Data", SourceRange = new CellRange(new CellAddress(0, 0), new CellAddress(rows.Length, 1)),
            DestinationSheet = "Out", Destination = new CellAddress(0, 0),
            Fields =
            [
                new PivotField { SourceName = "City", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        });
    }

    private PivotTable Build(Workbook book, PivotDefinition pivot) => Engine().Build(pivot, new PivotSources().Open(book, pivot)!);

    private string Rows(PivotTable table) =>
        string.Join(" ", table.Rows.Select((node, at) => $"{string.Join("/", node.Path)}{(node.Kind == PivotNodeKind.Item ? "" : "*")}={table.Value(at, 0).AsNumber()}"));

    private (CellValue, double)[] Cities => [(CellValue.Text("Rome"), 1), (CellValue.Text("Milan"), 2), (CellValue.Text("Paris"), 4), (CellValue.Text("Lyon"), 8)];

    [Fact]
    public void Groups_of_groups_are_fields_of_their_own_with_subtotals()
    {
        var (book, pivot) = Book(Cities);
        pivot = _levels.Group(pivot, pivot.Fields[0], ["Rome", "Milan"], "G")!;
        pivot = _levels.Group(pivot, pivot.In(PivotArea.Row).First(), ["Paris", "Lyon"], "G")!;
        pivot = _levels.Group(pivot, pivot.In(PivotArea.Row).First(), ["G1", "G2"], "G")!;

        Assert.Equal(["City3", "City2", "City"], pivot.In(PivotArea.Row).Select(field => field.Label));
        var rows = Rows(Build(book, pivot));
        Assert.StartsWith("G3=15 G3/G1=3 G3/G1/Milan=2 G3/G1/Rome=1 G3/G1*=3 G3/G2=12", rows, StringComparison.Ordinal);
        Assert.EndsWith("G3*=15 *=15", rows, StringComparison.Ordinal);
    }

    [Fact]
    public void Regrouping_moves_items_between_groups_without_breaking_the_outer_level()
    {
        var (book, pivot) = Book(Cities);
        pivot = _levels.Group(pivot, pivot.Fields[0], ["Rome", "Milan"], "G")!;
        pivot = _levels.Group(pivot, pivot.In(PivotArea.Row).First(), ["G1", "Paris"], "G")!;
        pivot = _levels.Group(pivot, pivot.In(PivotArea.Row).Last(), ["Rome", "Lyon"], "G")!;

        var table = Build(book, pivot);
        var parents = table.Rows.Where(node => node.Path.Count == 2).GroupBy(node => node.Path[1]);
        Assert.All(parents, parent => Assert.Single(parent.Select(node => node.Path[0]).Distinct()));
    }

    [Fact]
    public void Ungrouping_the_last_group_removes_the_level()
    {
        var (_, pivot) = Book(Cities);
        var grouped = _levels.Group(pivot, pivot.Fields[0], ["Rome", "Milan"], "G")!;
        var plain = _levels.Ungroup(grouped, grouped.In(PivotArea.Row).First(), ["G1"])!;
        Assert.Equal("City", Assert.Single(plain.In(PivotArea.Row)).Label);
        Assert.Equal(0, plain.In(PivotArea.Row).Single().AreaOrder);
    }

    private (CellValue, double)[] Dates => [(CellValue.Number(45292), 1), (CellValue.Number(45323), 2), (CellValue.Number(45658), 4)];

    [Fact]
    public void Dates_group_by_several_levels_at_once_and_ungroup_together()
    {
        var (book, pivot) = Book(Dates);
        pivot = _levels.GroupDates(pivot, pivot.Fields[0], [DateGrouping.Months, DateGrouping.Years], level => level.ToString())!;
        Assert.Equal(["Years", "City"], pivot.In(PivotArea.Row).Select(field => field.Label));
        Assert.StartsWith("2024=3 2024/01=1 2024/02=2 2024*=3 2025=4 2025/01=4", Rows(Build(book, pivot)), StringComparison.Ordinal);

        var monthsOnly = _levels.GroupDates(pivot, pivot.In(PivotArea.Row).First(), [DateGrouping.Months], level => level.ToString())!;
        Assert.Equal("01=5 02=2 *=7", Rows(Build(book, monthsOnly)));

        var plain = _levels.Ungroup(pivot, pivot.In(PivotArea.Row).First(), [])!;
        Assert.Equal("45292=1 45323=2 45658=4 *=7", Rows(Build(book, plain)));
    }

    [Fact]
    public void Collapsed_items_hide_their_details_and_keep_their_totals()
    {
        var (book, pivot) = Book(Dates);
        pivot = _levels.GroupDates(pivot, pivot.Fields[0], [DateGrouping.Months, DateGrouping.Years], level => level.ToString())!;
        pivot = _levels.ShowDetail(pivot, pivot.In(PivotArea.Row).First(), ["2024"], shown: false)!;
        Assert.Equal("2024=3 2025=4 2025/01=4 2025*=4 *=7", Rows(Build(book, pivot)));

        var share = pivot with { Fields = [.. pivot.Fields.Select(field => field.Area == PivotArea.Value ? field with { DisplayMode = ValueDisplayMode.PercentOfTotal } : field)] };
        Assert.Equal(1, Build(book, share).Value(4, 0).AsNumber(), 9);
    }

    [Fact]
    public void Ungrouped_dates_keep_the_number_format_of_their_source()
    {
        var (book, pivot) = Book(Dates);
        var data = book.FindSheet("Data")!;
        var dated = book.Styles.Intern(CellStyle.Default with { NumberFormatId = 14 });
        for (var row = 1; row <= data.LastUsedRow; row++) data.SetStyle(new CellAddress(row, 0), dated);
        var coordinator = new PivotCoordinator(Engine(), new PivotRenderer());
        Assert.True(coordinator.Apply(book, pivot, _labels).Succeeded);
        var output = book.FindSheet("Out")!;
        Assert.Equal(14, book.Styles.Get(output.StyleIdAt(new CellAddress(1, 0))).NumberFormatId);
        Assert.Equal(45292, output.GetValue(new CellAddress(1, 0)).AsNumber());
    }

    [Fact]
    public void A_field_outside_the_layout_and_a_date_range_still_filter()
    {
        var (book, pivot) = Book(Dates);
        pivot = pivot with
        {
            Fields = [pivot.Fields[1], pivot.Fields[0] with { Area = PivotArea.Unused, ExcludedValues = ["45292"] }],
        };
        Assert.Equal("*=6", Rows(Build(book, pivot)));
        pivot = pivot with { DateRanges = [new PivotDateRange("City", new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31))] };
        Assert.Equal("*=2", Rows(Build(book, pivot)));
    }

    [Fact]
    public void A_snapshot_survives_changes_outside_its_range_only()
    {
        var (book, pivot) = Book(Cities);
        var sources = new SnapshotPivotSources(new PivotSources());
        var first = sources.Open(book, pivot);
        var data = book.FindSheet("Data")!;
        data.SetValue(new CellAddress(50, 5), CellValue.Number(1));
        data.SetStyle(new CellAddress(1, 0), 3);
        Assert.Same(first, sources.Open(book, pivot));
        data.SetValue(new CellAddress(1, 0), CellValue.Text("Bari"));
        Assert.NotSame(first, sources.Open(book, pivot));
        Assert.Equal("Bari", sources.Open(book, pivot)!.ValueAt(0, 0).AsText());
    }
}
