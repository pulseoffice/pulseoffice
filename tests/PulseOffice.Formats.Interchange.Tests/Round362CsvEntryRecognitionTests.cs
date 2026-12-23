using System.Globalization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Interchange.Tests;

public sealed class Round362CsvEntryRecognitionTests
{
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");
    private static readonly CsvOptions Options = CsvOptions.Default with { Culture = Italian };
    private static readonly CellInputRecognizer Entries = new(new FixedSpreadsheetLocale(Italian));
    private readonly CsvValueReader _reader = new(Entries);

    [Theory]
    [InlineData("05/04/24")]
    [InlineData("€ 7,00")]
    public void A_field_typed_into_a_cell_is_read_from_csv_as_the_same_value(string text)
    {
        var typed = Entries.Recognize(text);
        var imported = _reader.Interpret(text, Options);

        Assert.Equal(ValueKind.Number, imported.Value.Kind);
        Assert.Equal(typed.Value.AsNumber(), imported.Value.AsNumber());
        Assert.Equal(typed.FormatCode, imported.FormatCode);
    }

    [Fact]
    public void An_impossible_date_stays_text()
    {
        Assert.Equal(ValueKind.Text, _reader.Interpret("15/13/2024", Options).Value.Kind);
    }
}
