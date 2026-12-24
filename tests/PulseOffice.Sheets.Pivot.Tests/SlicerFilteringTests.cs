using System.Globalization;
using PulseOffice.Document.Slicers;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Pivot.Slicers;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class SlicerFilteringTests
{
    private sealed class CountingGrouping : IPivotGrouping
    {
        private readonly PivotGrouping _inner = new();

        public int Keys { get; private set; }

        public string KeyOf(CellValue value, PivotField field)
        {
            Keys++;
            return _inner.KeyOf(value, field);
        }

        public double? OrderOf(string key, PivotField field) => _inner.OrderOf(key, field);

        public int CatchAllOf(string key, PivotField field) => _inner.CatchAllOf(key, field);
    }

    private readonly CountingGrouping _grouping = new();
    private readonly PivotLabels _labels = new("Total", "Total {0}", "(blank)") { Culture = CultureInfo.InvariantCulture };
    private readonly SlicerFiltering _filtering;
    private readonly SlicerFollower _follower;
    private readonly PivotCoordinator _pivots;

    public SlicerFilteringTests()
    {
        var sources = new SnapshotPivotSources(new PivotSources());
        var keys = new PivotKeyColumns(_grouping);
        var fields = new SlicerFields();
        var tables = new SlicerTables();
        _follower = new SlicerFollower(new SlicerItems(sources, keys, _grouping, fields, tables, new SheetFilterService(),
            new NumberFormatter(CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial))));
        _pivots = new PivotCoordinator(new PivotEngine(new PivotAggregator(), _grouping, new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()), keyColumns: keys),
            new PivotRenderer(), sources, null, _follower);
        _filtering = new SlicerFiltering(_pivots, sources, keys, fields, tables, _follower);
    }

    private Workbook Book()
    {
        var book = new Workbook();
        var data = book.AddSheet("Data");
        (string, string, double)[] rows = [("North", "Tea", 1), ("South", "Tea", 2), ("North", "Rum", 4), ("East", "Rum", 8)];
        string[] headers = ["Region", "Item", "Amount", "Date"];
        for (var column = 0; column < headers.Length; column++) data.SetValue(new CellAddress(0, column), CellValue.Text(headers[column]));
        for (var row = 0; row < rows.Length; row++)
        {
            data.SetValue(new CellAddress(row + 1, 0), CellValue.Text(rows[row].Item1));
            data.SetValue(new CellAddress(row + 1, 1), CellValue.Text(rows[row].Item2));
            data.SetValue(new CellAddress(row + 1, 2), CellValue.Number(rows[row].Item3));
            data.SetValue(new CellAddress(row + 1, 3), CellValue.Number(45292 + 40 * row));
        }
        foreach (var name in new[] { "A", "B" })
            Assert.True(_pivots.Apply(book, new PivotDefinition
            {
                Id = name, Name = name, SourceSheet = "Data", SourceRange = new CellRange(CellAddress.First, new CellAddress(4, 3)), DestinationSheet = name, Destination = CellAddress.First,
                Fields =
                [
                    new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                    new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value },
                ],
            }, _labels).Succeeded);
        return book;
    }

    private SlicerObject Place(Workbook book, SlicerTarget target)
    {
        book.Sheets[0].Objects.Add(new PlacedObject { Id = "s", Anchor = CellAddress.First, Content = new SlicerObject { Id = "s", StyleName = SlicerObject.DefaultStyle, Target = target } });
        _follower.Follow(book, _labels);
        return Shown(book);
    }

    private SlicerObject Shown(Workbook book) => (SlicerObject)book.Sheets[0].Objects[^1].Content;

    private double Total(Workbook book, string pivot)
    {
        var sheet = book.FindSheet(pivot)!;
        return sheet.GetValue(new CellAddress(sheet.LastUsedRow, 1)).AsNumber();
    }

    [Fact]
    public void Selecting_filters_every_connected_pivot_and_clearing_removes_the_filter()
    {
        var book = Book();
        var slicer = Place(book, new SlicerTarget { FieldName = "Item", PivotIds = ["A", "B"] });
        Assert.Equal(["Rum", "Tea"], slicer.Items.Select(item => item.Label));

        Assert.True(_filtering.Select(book, slicer, ["Tea"], _labels).Succeeded);
        Assert.Equal((3, 3), (Total(book, "A"), Total(book, "B")));
        Assert.Equal([false, true], Shown(book).Items.Select(item => item.Selected));

        Assert.True(_filtering.Select(book, Shown(book), null, _labels).Succeeded);
        Assert.Equal(15, Total(book, "A"));
        Assert.All(book.Pivots, pivot => Assert.Equal(2, pivot.Fields.Count));
    }

    [Fact]
    public void Items_without_data_are_marked_and_go_last()
    {
        var book = Book();
        var regions = Place(book, new SlicerTarget { FieldName = "Region", PivotIds = ["A"] });
        var items = regions with { Id = "i", Target = new SlicerTarget { FieldName = "Item", PivotIds = ["A"] } };
        _filtering.Select(book, items, ["Tea"], _labels);
        Assert.Equal([("North", true), ("South", true), ("East", false)], Shown(book).Items.Select(item => (item.Label, item.HasData)));
    }

    [Fact]
    public void A_click_reads_no_source_cell_again()
    {
        var book = Book();
        var slicer = Place(book, new SlicerTarget { FieldName = "Region", PivotIds = ["A", "B"] });
        var before = _grouping.Keys;
        _filtering.Select(book, slicer, ["North"], _labels);
        _filtering.Select(book, Shown(book), ["South"], _labels);
        Assert.Equal(before, _grouping.Keys);
    }

    [Fact]
    public void A_table_slicer_sets_the_filter_of_its_column()
    {
        var book = Book();
        book.DatabaseRanges.Define(new DatabaseRange { Name = "Sales", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(4, 3)) });
        var slicer = Place(book, new SlicerTarget { FieldName = "Region", TableName = "Sales" });
        _filtering.Select(book, slicer, ["North"], _labels);
        var filter = Assert.Single(book.DatabaseRanges.Find("Sales")!.Filters);
        Assert.Equal(["North"], filter.AllowedValues!);
        Assert.False(filter.IncludeBlanks);
        Assert.Equal(["North"], Shown(book).Items.Where(item => item.Selected).Select(item => item.Label));
        _filtering.Select(book, Shown(book), null, _labels);
        Assert.Empty(book.DatabaseRanges.Find("Sales")!.Filters);
    }

    [Fact]
    public void A_timeline_filters_by_period()
    {
        var book = Book();
        var timeline = new TimelineObject { Id = "t", StyleName = TimelineObject.DefaultStyle, Target = new SlicerTarget { FieldName = "Date", PivotIds = ["A"] } };
        book.Sheets[0].Objects.Add(new PlacedObject { Id = "t", Anchor = CellAddress.First, Content = timeline });
        _filtering.Select(book, timeline, new DateOnly(2024, 1, 1), new DateOnly(2024, 2, 29), _labels);
        Assert.Equal((3, 15), (Total(book, "A"), Total(book, "B")));
        var shown = (TimelineObject)book.Sheets[0].Objects[^1].Content;
        Assert.Equal((new DateOnly(2024, 1, 1), new DateOnly(2024, 4, 30), new DateOnly(2024, 2, 29)), (shown.First, shown.Last, shown.SelectedLast!.Value));
    }

    [Fact]
    public void Connecting_and_removing_pivots_moves_the_filter_with_them()
    {
        var book = Book();
        var slicer = Place(book, new SlicerTarget { FieldName = "Item", PivotIds = ["A"] });
        _filtering.Select(book, slicer, ["Tea"], _labels);
        Assert.True(_filtering.Connect(book, Shown(book), ["B"], _labels).Succeeded);
        Assert.Equal((15, 3), (Total(book, "A"), Total(book, "B")));
        _pivots.Remove(book, "B");
        Assert.Empty(Shown(book).Target.PivotIds);
    }

    [Fact]
    public void A_duplicated_sheet_gets_slicers_of_its_own_pivots_and_tables()
    {
        var book = Book();
        book.DatabaseRanges.Define(new DatabaseRange { Name = "Sales", SheetIndex = 1, Range = new CellRange(new CellAddress(10, 5), new CellAddress(12, 6)) });
        foreach (var target in new[] { new SlicerTarget { FieldName = "Item", PivotIds = ["A", "B"] }, new SlicerTarget { FieldName = "Item", TableName = "Sales" } })
            book.Sheets[1].Objects.Add(new PlacedObject { Id = target.TableName ?? "s", Anchor = CellAddress.First, Content = new SlicerObject { Id = "s", StyleName = SlicerObject.DefaultStyle, Target = target } });

        var copy = new SheetDuplicator().Duplicate(book, book.Sheets[1], "Copy");

        var targets = copy.Sheet.Objects.Select(placed => ((SlicerObject)placed.Content).Target).ToList();
        Assert.Equal([copy.Pivots.Single().Id, "B"], targets[0].PivotIds);
        Assert.Equal(copy.Tables.Single().Table.Name, targets[1].TableName);
    }

    [Fact]
    public void A_table_slicer_follows_the_names_of_its_table_and_column()
    {
        var book = new Workbook();
        book.AddSheet("Data").Objects.Add(new PlacedObject { Id = "s", Anchor = CellAddress.First, Content = new SlicerObject { Id = "s", StyleName = SlicerObject.DefaultStyle, Target = new SlicerTarget { FieldName = "Item", TableName = "Sales" } } });

        new TableReferenceOwners().Rename(book, [new TableRename("sales", "Orders", null, null), new TableRename("Orders", null, "Item", "Product")]);

        Assert.Equal(new SlicerTarget { FieldName = "Product", TableName = "Orders" }, Shown(book).Target);
    }
}
