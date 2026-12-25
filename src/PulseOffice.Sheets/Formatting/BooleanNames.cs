using System.Globalization;

namespace PulseOffice.Sheets.Formatting;

public interface IBooleanNames
{
    string Name(bool value);
}

public sealed class CultureBooleanNames(CultureInfo culture) : IBooleanNames
{
    public string Name(bool value)
    {
        var words = SpreadsheetVocabulary.Shared.For(culture.Name);
        return value ? words.True : words.False;
    }
}
