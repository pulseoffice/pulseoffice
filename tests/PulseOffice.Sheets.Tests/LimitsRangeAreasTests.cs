using PulseOffice.Document.Tables;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class LimitsRangeAreasTests
{
    private readonly RangeAreas _areas = new();

    private static CellRange R(string text)
    {
        Assert.True(CellRange.TryParseA1(text, out var range));
        return range;
    }

    private static IReadOnlyList<CellRange> All(string text) => [.. text.Split(' ').Select(R)];

    private static string Text(IEnumerable<CellRange>? areas) => areas is null ? "none" : string.Join(' ', areas);

    [Theory]
    [InlineData("A1:C3", "B2", "A1:C1 A2 C2 A3:C3")]
    [InlineData("A1:C3 E1", "E1", "A1:C3")]
    [InlineData("A1", "A1", "")]
    public void Taking_a_range_away_leaves_the_pieces_around_it(string from, string removed, string left) =>
        Assert.Equal(left, Text(_areas.Without(All(from), R(removed))));

    [Fact]
    public void Overlapping_areas_become_distinct_and_separate_ones_stay_the_same_list()
    {
        var separate = All("A1:B2 D4");
        Assert.Same(separate, _areas.Disjoint(separate));

        var distinct = _areas.Disjoint(All("A1:B2 B2:C3"));
        Assert.Equal(7, distinct.Sum(area => area.CellCount));
        Assert.Equal(7, distinct.SelectMany(area => area.Cells()).Distinct().Count());
    }

    [Theory]
    [InlineData("A1:A3 C1:C3", true)]
    [InlineData("A1 C1 A3 C3", true)]
    [InlineData("A1:B2 D4", false)]
    [InlineData("A1:A3 A2:A4", false)]
    public void Areas_line_up_only_when_they_share_rows_or_columns(string areas, bool aligned) =>
        Assert.Equal(aligned, _areas.Aligned(All(areas)) is not null);

    [Fact]
    public void A_compact_range_leads_back_to_its_original_areas()
    {
        var aligned = _areas.Aligned(All("A1:A3 C1:C3"))!;

        Assert.Equal((3, 2), (aligned.RowCount, aligned.ColumnCount));
        Assert.Equal("C2:C3", Text(aligned.Origins(R("B2:B3"))));
        Assert.Equal("A1 C1", Text(aligned.Origins(R("A1:B1"))));
    }

    [Fact]
    public void Scattered_cells_are_covered_by_whole_blocks() =>
        Assert.Equal("A1:B2 D1:D2 A4:B4", Text(_areas.Covering(All("A1:B2 D1:D2 A4:B4").SelectMany(area => area.Cells()))));

    private static (Workbook Workbook, Worksheet Sheet, DatabaseRange Table) Table(string? style)
    {
        var workbook = Workbook.CreateDefault();
        var table = new DatabaseRange { Name = "T", SheetIndex = 0, Range = R("A1:B4"), StyleName = style, Banding = TableBanding.Standard };
        workbook.DatabaseRanges.Define(table);
        foreach (var address in table.Range.Cells()) workbook.Sheets[0][address] = new Cell { Value = Values.CellValue.Number(1) };
        return (workbook, workbook.Sheets[0], table);
    }

    private static CellStyle At(Workbook workbook, string cell) => workbook.Styles.Get(workbook.Sheets[0].StyleIdAt(R(cell).Start));

    private static void Set(Workbook workbook, string cell, Func<CellStyle, CellStyle> change) =>
        workbook.Sheets[0].SetStyle(R(cell).Start, workbook.Styles.Intern(change(At(workbook, cell))));

    [Fact]
    public void The_look_of_a_table_gives_way_to_formats_set_on_its_cells_and_changes_under_them()
    {
        var (workbook, _, plain) = Table(null);
        var layer = new TableLookLayer(new TableStylePresets());
        var edge = new BorderEdge(BorderStyle.Double, "#FF00FF", Twip.FromPoints(2));
        Set(workbook, "A1", style => style with { BackgroundHex = "#123456" });
        Set(workbook, "A3", style => style with { BackgroundHex = "#ABCDEF", Font = style.Font with { Bold = true, ColorHex = "#010203" }, Borders = style.Borders with { Top = edge } });

        var blue = plain with { StyleName = "boxListBlue" };
        layer.Lay(workbook, plain, blue);

        Assert.Equal("#123456", At(workbook, "A1").BackgroundHex);
        Assert.True(At(workbook, "A1").Font.Bold);
        Assert.Equal("#2563EB", At(workbook, "B1").BackgroundHex, ignoreCase: true);
        Assert.Equal("#DBEAFE", At(workbook, "B3").BackgroundHex, ignoreCase: true);
        Assert.Equal(("#ABCDEF", true, "#010203", edge), (At(workbook, "A3").BackgroundHex, At(workbook, "A3").Font.Bold, At(workbook, "A3").Font.ColorHex, At(workbook, "A3").Borders.Top));

        Set(workbook, "B1", style => style with { Font = style.Font with { Bold = false } });
        layer.Lay(workbook, blue, blue with { StyleName = "boxListRed" });

        Assert.Equal("#DC2626", At(workbook, "B1").BackgroundHex, ignoreCase: true);
        Assert.False(At(workbook, "B1").Font.Bold);
        Assert.Equal("#FEE2E2", At(workbook, "B3").BackgroundHex, ignoreCase: true);
        Assert.Equal("#ABCDEF", At(workbook, "A3").BackgroundHex);

        var red = blue with { StyleName = "boxListRed" };
        layer.Lay(workbook, red, red with { Range = R("A1:A4") });
        Assert.Null(At(workbook, "B3").BackgroundHex);
        Assert.Equal("#ABCDEF", At(workbook, "A3").BackgroundHex);
    }

    [Fact]
    public void Bands_are_regular_again_after_rows_moved_and_undo_gives_the_styles_back()
    {
        var (workbook, sheet, plain) = Table(null);
        var layer = new TableLookLayer(new TableStylePresets());
        var green = plain with { StyleName = "boxListGreen" };
        layer.Lay(workbook, plain, green);
        workbook.DatabaseRanges.Define(green);
        var band = sheet.StyleIdAt(R("A3").Start);
        sheet.SetStyle(R("A2").Start, band);
        var history = new PulseOffice.Document.Commands.UndoStack();

        layer.Refresh(workbook, 0, null, history, "x");

        Assert.Null(At(workbook, "A2").BackgroundHex);
        history.Undo();
        Assert.Equal(band, sheet.StyleIdAt(R("A2").Start));
    }
}
