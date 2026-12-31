using System.Globalization;
using PulseOffice.Formats.Interchange;

namespace PulseOffice.Sheets.UI.Dialogs;

public interface ICsvKeptOptions
{
    CsvOptions For(CsvOptions read, CsvOptions detected, CsvOptions defaults);
}

public sealed class CsvKeptOptions : ICsvKeptOptions
{
    public CsvOptions For(CsvOptions read, CsvOptions detected, CsvOptions defaults)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(defaults);
        var assumed = detected.CultureAssumed && string.Equals(read.Culture.Name, detected.Culture.Name, StringComparison.OrdinalIgnoreCase);
        return read with
        {
            Delimiter = read.Delimiter with
            {
                OtherSeparators = string.Empty,
                MergeSeparators = false,
                Quote = read.Delimiter.Quote ?? '"',
                AlwaysQuote = detected.Delimiter.AlwaysQuote,
            },
            Encoding = read.Encoding.CodePage == detected.Encoding.CodePage ? detected.Encoding : read.Encoding,
            Culture = assumed ? WithNumbersOf(read.Culture, defaults.Culture, read.Delimiter.Separator) : read.Culture,
            CultureAssumed = false,
            GuardFormulas = false,
        };
    }

    private CultureInfo WithNumbersOf(CultureInfo culture, CultureInfo own, char separator)
    {
        if (own.NumberFormat.NumberDecimalSeparator == separator.ToString()) return culture;
        var mixed = (CultureInfo)culture.Clone();
        mixed.NumberFormat = own.NumberFormat;
        return mixed;
    }
}
