using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round378FlashFillDateTests
{
    private static readonly FlashFill Fill = new(new SheetRegions(), new FlashFillInference(),
        new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(System.Globalization.CultureInfo.InvariantCulture, DateTime.FromOADate)),
        new FlashFillValues(), new FilterColumnDates());

    private static Worksheet Dates(out int longDate)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        var iso = workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register("yyyy-mm-dd") });
        longDate = workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register("d mmmm yyyy") });
        DateTime[] days = [new(2026, 1, 15), new(2026, 3, 2), new(2025, 12, 31)];
        for (var row = 0; row < days.Length; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Number(days[row].ToOADate()));
            sheet.SetStyle(new CellAddress(row, 0), iso);
        }
        return sheet;
    }

    [Fact]
    public void A_date_example_fills_real_dates_with_the_example_format()
    {
        var sheet = Dates(out var longDate);
        sheet.SetValue(new CellAddress(0, 1), CellValue.Number(new DateTime(2026, 1, 15).ToOADate()));
        sheet.SetStyle(new CellAddress(0, 1), longDate);

        var plan = Fill.Plan(sheet, new CellAddress(0, 1))!;

        Assert.Equal(new DateTime(2026, 3, 2).ToOADate(), plan.Values[new CellAddress(1, 1)].AsNumber());
        Assert.Equal(ValueKind.Number, plan.Values[new CellAddress(2, 1)].Kind);
        Assert.Equal(longDate, plan.StyleId);
    }

    [Fact]
    public void A_number_example_takes_a_date_part_and_a_mismatched_one_is_refused()
    {
        var sheet = Dates(out _);
        sheet.SetValue(new CellAddress(0, 1), CellValue.Number(1));
        Assert.Equal(3, Fill.Plan(sheet, new CellAddress(0, 1))!.Values[new CellAddress(1, 1)].AsNumber());

        sheet.SetValue(new CellAddress(0, 1), CellValue.Number(77));
        Assert.Null(Fill.Plan(sheet, new CellAddress(0, 1)));
    }
}
