using System.Globalization;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Formatting;

public interface IErrorNames
{
    string Name(CellError error);

    CellError? Parse(string text);

    (CellError Error, int Length)? At(string text, int index);
}

public sealed class CultureErrorNames(string language) : IErrorNames
{
    public CultureErrorNames(CultureInfo culture) : this(culture.Name)
    {
    }

    private readonly SpreadsheetWords _local = SpreadsheetVocabulary.Shared.For(language);

    private IEnumerable<KeyValuePair<CellError, string>> Known => _local.Errors.Concat(SpreadsheetVocabulary.Shared.English.Errors);

    public string Name(CellError error) => _local.Errors.GetValueOrDefault(error == CellError.Circular ? CellError.Value : error, string.Empty);

    public (CellError Error, int Length)? At(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var (error, name) in Known)
        {
            if (!_local.Match.StartsAt(text, index, name)) continue;
            var end = index + name.Length;
            if (end >= text.Length || !char.IsLetterOrDigit(text[end - 1]) || !char.IsLetterOrDigit(text[end])) return (error, name.Length);
        }
        return null;
    }

    public CellError? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        return Known.Where(entry => _local.Match.Equals(entry.Value, trimmed)).Select(entry => (CellError?)entry.Key).FirstOrDefault();
    }
}
