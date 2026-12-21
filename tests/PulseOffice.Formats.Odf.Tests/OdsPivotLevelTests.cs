using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdsPivotLevelTests
{
    private static PivotField Key(DateGrouping grouping = DateGrouping.None) =>
        new() { SourceName = "Key", SourceColumnIndex = 0, Area = PivotArea.Row, DateGrouping = grouping, DatePartOnly = grouping != DateGrouping.None };

    private static PivotDefinition Crossed(double[] keys, params PivotField[] fields)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Key"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        for (var row = 0; row < keys.Length; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 0), CellValue.Number(keys[row]));
            sheet.SetValue(new CellAddress(row + 1, 1), CellValue.Number(1));
        }
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "0123456789abcdef0123456789abcdef", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(keys.Length, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4), OutputRange = new CellRange(new CellAddress(0, 4), new CellAddress(4, 5)),
            DateRanges = [new PivotDateRange("Key", new DateOnly(2024, 1, 1), new DateOnly(2024, 6, 30))],
            Fields = [.. fields.Select((field, order) => field with { AreaOrder = order }), new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value }],
        });
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        return Assert.Single(new OdsReader().Read(stream).Value!.Pivots);
    }

    [Fact]
    public void Date_levels_hidden_and_collapsed_items_come_back()
    {
        var back = Crossed([45306, 45337, 45672],
            Key(DateGrouping.Years) with { DisplayName = "Years", CollapsedItems = ["2025"] },
            Key(DateGrouping.Months) with { ExcludedValues = ["02"] });

        var rows = back.In(PivotArea.Row).ToList();
        Assert.Equal(["Years", "Key"], rows.Select(field => field.Label));
        Assert.Equal(["Key", "Key"], rows.Select(field => field.SourceName));
        Assert.All(rows, field => Assert.True(field.DatePartOnly));
        Assert.Contains("2025", rows[0].CollapsedItems);
        Assert.Contains("02", rows[1].ExcludedValues);
        Assert.Equal(new DateOnly(2024, 6, 30), Assert.Single(back.DateRanges).Last);
    }

    [Fact]
    public void Calendar_months_stay_calendar_months()
    {
        var field = Assert.Single(Crossed([45306, 45672], Key(DateGrouping.Months) with { DatePartOnly = false, ExcludedValues = ["2024-01"] }).In(PivotArea.Row));
        Assert.False(field.DatePartOnly);
        Assert.Contains("2024-01", field.ExcludedValues);
    }

    [Fact]
    public void Groups_of_groups_and_unplaced_filters_come_back()
    {
        var back = Crossed([1, 2, 3, 4],
            Key() with { DisplayName = "Key3", ManualGroups = [new PivotItemGroup("Most", ["1", "2", "3"])] },
            Key() with { DisplayName = "Key2", ManualGroups = [new PivotItemGroup("Low", ["1", "2"])] },
            Key(),
            new PivotField { SourceName = "Amount", SourceColumnIndex = 1, ExcludedValues = ["7"] });

        var rows = back.In(PivotArea.Row).ToList();
        Assert.Equal(["Key3", "Key2", "Key"], rows.Select(field => field.Label));
        Assert.Superset(new HashSet<string> { "1", "2", "3" }, rows[0].ManualGroups.Single().Items.ToHashSet());
        Assert.Superset(new HashSet<string> { "1", "2" }, rows[1].ManualGroups.Single().Items.ToHashSet());
        Assert.DoesNotContain("3", rows[1].ManualGroups.Single().Items);
        Assert.Contains("7", Assert.Single(back.Fields, field => field.Area == PivotArea.Unused).ExcludedValues);
    }
}
