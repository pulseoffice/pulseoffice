using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round354EditTextEpochTests
{
    [Fact]
    public void The_edit_text_of_a_date_follows_the_workbook_epoch_given_not_the_ambient_one()
    {
        var texts = new CellEditText(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")), new NumberFormatParser());

        Assert.Equal("15/01/2024", texts.Value(CellValue.Number(43844), "yyyy-mm-dd", new DateOnly(1904, 1, 1)));
    }
}
