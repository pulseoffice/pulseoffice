using System.Globalization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round350ErrorNamesTests
{
    [Fact]
    public void Spanish_shows_and_reads_not_available_as_Excel_does()
    {
        var spanish = new CultureErrorNames(CultureInfo.GetCultureInfo("es-ES"));

        Assert.Equal("#N/A", spanish.Name(CellError.NotAvailable));
        Assert.Equal(CellError.NotAvailable, spanish.Parse("#N/A"));
        Assert.Equal("#N/D", new CultureErrorNames(CultureInfo.GetCultureInfo("it-IT")).Name(CellError.NotAvailable));
    }

    [Fact]
    public void The_error_message_text_uses_the_interface_language_name() =>
        Assert.Equal("#¡DIV/0!", new CellEditText(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("es-ES")), new NumberFormatParser())
            .Value(CellValue.FromError(CellError.DivideByZero), "General"));
}
