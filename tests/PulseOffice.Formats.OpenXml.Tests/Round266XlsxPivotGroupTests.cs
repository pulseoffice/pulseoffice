using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Workbook = PulseOffice.Sheets.Workbook;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round266XlsxPivotGroupTests
{
    private static Workbook Pivoted(PivotField grouped, params double[] keys)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Key"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        for (var row = 0; row < keys.Length; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 0), CellValue.Number(keys[row]));
            sheet.SetValue(new CellAddress(row + 1, 1), CellValue.Number(row + 1));
        }

        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(keys.Length, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4),
            OutputRange = new CellRange(new CellAddress(0, 4), new CellAddress(4, 5)),
            Fields = [grouped, new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value }],
        });
        return workbook;
    }

    private static PivotField Key(DateGrouping grouping = DateGrouping.None, double? interval = null) =>
        new() { SourceName = "Key", SourceColumnIndex = 0, Area = PivotArea.Row, DateGrouping = grouping, NumericGroupInterval = interval };

    private static MemoryStream Written(Workbook workbook)
    {
        var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        return stream;
    }

    private static readonly double[] AcrossYears = [45306, 45337, 45672];

    [Fact]
    public void Months_across_years_are_written_with_a_derived_years_field()
    {
        using var stream = Written(Pivoted(Key(DateGrouping.Months), AcrossYears));
        using var document = SpreadsheetDocument.Open(stream, false);
        var cacheFields = document.WorkbookPart!.PivotTableCacheDefinitionParts.Single().PivotCacheDefinition!.CacheFields!.Elements<CacheField>().ToList();
        var table = document.WorkbookPart.WorksheetParts.SelectMany(part => part.PivotTableParts).Single().PivotTableDefinition!;

        Assert.Equal(3, cacheFields.Count);
        Assert.Equal(GroupByValues.Months, cacheFields[0].FieldGroup!.GetFirstChild<RangeProperties>()!.GroupBy!.Value);
        Assert.Equal(2u, cacheFields[0].FieldGroup!.ParentId!.Value);
        Assert.False(cacheFields[2].DatabaseField!.Value);
        Assert.Equal(0u, cacheFields[2].FieldGroup!.Base!.Value);
        Assert.Equal(["<1/15/2024", "2024", "2025", ">1/16/2025"],
            cacheFields[2].FieldGroup!.GetFirstChild<GroupItems>()!.Elements<StringItem>().Select(item => item.Val!.Value));
        Assert.Equal([2, 0], table.RowFields!.Elements<Field>().Select(field => field.Index!.Value));
        Assert.Equal(3u, table.PivotFields!.Count!.Value);
    }

    [Fact]
    public void Grouped_months_and_number_ranges_come_back_and_declare_no_loss()
    {
        var months = Pivoted(Key(DateGrouping.Months), AcrossYears);
        var ranges = Pivoted(Key(interval: 10), 3, 14, 27);

        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(months).Losses, loss => loss.Code == "XLSX030");
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(ranges).Losses, loss => loss.Code == "XLSX030");
        using var monthStream = Written(months);
        using var rangeStream = Written(ranges);
        Assert.Equal(DateGrouping.Months, Assert.Single(Assert.Single(new XlsxReader().Read(monthStream).Value!.Pivots).In(PivotArea.Row)).DateGrouping);
        Assert.Equal(10, Assert.Single(Assert.Single(new XlsxReader().Read(rangeStream).Value!.Pivots).In(PivotArea.Row)).NumericGroupInterval);
    }

    [Fact]
    public void Hidden_items_of_a_grouping_come_back_and_are_not_declared()
    {
        var calendar = Pivoted(Key(DateGrouping.Months) with { ExcludedValues = ["2024-01"] }, AcrossYears);
        var parts = Pivoted(Key(DateGrouping.Months) with { DatePartOnly = true, ExcludedValues = ["02"] }, AcrossYears);
        var ranges = Pivoted(Key(interval: 10) with { ExcludedValues = ["10-20"] }, 3, 14, 27);

        foreach (var (workbook, hidden) in new[] { (calendar, "2024-01"), (parts, "02"), (ranges, "10-20") })
        {
            Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX030");
            using var stream = Written(workbook);
            var field = Assert.Single(Assert.Single(new XlsxReader().Read(stream).Value!.Pivots).In(PivotArea.Row));
            Assert.Equal([hidden], field.ExcludedValues);
            Assert.Equal(workbook.Pivots[0].Fields[0].DatePartOnly, field.DatePartOnly);
        }
    }

    private static PivotField[] Levels(params PivotField[] levels) => [.. levels.Select((level, order) => level with { AreaOrder = order })];

    private static Workbook Leveled(double[] keys, params PivotField[] levels)
    {
        var workbook = Pivoted(levels[0], keys);
        workbook.Pivots[0] = workbook.Pivots[0] with { Fields = [.. Levels(levels), workbook.Pivots[0].Fields[^1]] };
        return workbook;
    }

    private static PivotDefinition Back(Workbook workbook)
    {
        using var stream = Written(workbook);
        return Assert.Single(new XlsxReader().Read(stream).Value!.Pivots);
    }

    [Fact]
    public void Several_date_levels_are_fields_of_their_own()
    {
        var years = Key(DateGrouping.Years) with { DatePartOnly = true, DisplayName = "Years", CollapsedItems = ["2025"] };
        var months = Key(DateGrouping.Months) with { DatePartOnly = true };
        var back = Back(Leveled(AcrossYears, years, months));

        var rows = back.In(PivotArea.Row).ToList();
        Assert.Equal([DateGrouping.Years, DateGrouping.Months], rows.Select(field => field.DateGrouping));
        Assert.Equal(["Years", "Key"], rows.Select(field => field.Label));
        Assert.All(rows, field => Assert.Equal(0, field.SourceColumnIndex));
        Assert.Equal(["2025"], rows[0].CollapsedItems);
        Assert.Empty(rows[1].CollapsedItems);
    }

    [Fact]
    public void Groups_of_groups_are_written_over_the_level_below_and_come_back()
    {
        var inner = Key() with { DisplayName = "Key2", ManualGroups = [new PivotItemGroup("Low", ["1", "2"])] };
        var outer = Key() with { DisplayName = "Key3", ManualGroups = [new PivotItemGroup("Most", ["1", "2", "3"])] };
        var workbook = Leveled([1, 2, 3, 4], outer, inner, Key());

        using (var stream = Written(workbook))
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var cache = document.WorkbookPart!.PivotTableCacheDefinitionParts.Single().PivotCacheDefinition!.CacheFields!.Elements<CacheField>().ToList();
            Assert.Equal(["Key", "Amount", "Key2", "Key3"], cache.Select(field => field.Name!.Value));
            Assert.Equal(2u, cache[0].FieldGroup!.ParentId!.Value);
            Assert.Equal((0u, 3u), (cache[2].FieldGroup!.Base!.Value, cache[2].FieldGroup!.ParentId!.Value));
            Assert.Equal(2u, cache[3].FieldGroup!.Base!.Value);
            Assert.Equal([0u, 0u, 1u], cache[3].FieldGroup!.GetFirstChild<DiscreteProperties>()!.Elements<FieldItem>().Select(item => item.Val!.Value));
        }

        var rows = Back(workbook).In(PivotArea.Row).ToList();
        Assert.Equal(["Key3", "Key2", "Key"], rows.Select(field => field.Label));
        Assert.Equal(outer.ManualGroups, rows[0].ManualGroups);
        Assert.Equal(inner.ManualGroups, rows[1].ManualGroups);
        Assert.Empty(rows[2].ManualGroups);
    }

    [Fact]
    public void Date_ranges_hidden_unplaced_fields_and_date_formats_cross()
    {
        var workbook = Pivoted(Key() with { Area = PivotArea.Unused, ExcludedValues = ["45306"] }, AcrossYears);
        workbook.Sheets[0].SetStyle(new CellAddress(1, 0), workbook.Styles.Intern(PulseOffice.Sheets.Styling.CellStyle.Default with { NumberFormatId = 14 }));
        workbook.Pivots[0] = workbook.Pivots[0] with { DateRanges = [new PivotDateRange("Key", new DateOnly(2024, 1, 1), new DateOnly(2024, 6, 30))] };

        using (var stream = Written(workbook))
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            var cache = document.WorkbookPart!.PivotTableCacheDefinitionParts.Single().PivotCacheDefinition!.CacheFields!.Elements<CacheField>().First();
            Assert.Equal(14u, cache.NumberFormatId!.Value);
            Assert.Equal(3, cache.SharedItems!.Elements<DateTimeItem>().Count());
        }

        var back = Back(workbook);
        Assert.Equal(workbook.Pivots[0].DateRanges, back.DateRanges);
        var field = Assert.Single(back.Fields, field => field.Area == PivotArea.Unused);
        Assert.Equal(["45306"], field.ExcludedValues);
    }
}
