using System.Collections.Concurrent;
using System.Globalization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;

namespace PulseOffice.UI.Controls.Charts;

public interface IChartNumberFormats
{
    string Format(double value, string code, CultureInfo culture);

    string Shown(string canonical, CultureInfo culture);

    string Canonical(string shown, CultureInfo culture);
}

public sealed class ChartNumberFormats(INumberFormatParser parser, IDateEpoch epochs, FormatCodeVocabulary vocabulary) : IChartNumberFormats
{
    public ChartNumberFormats() : this(new NumberFormatParser(), new AmbientDateEpoch(), new FormatCodeVocabulary())
    {
    }

    private const double UnboundedWidth = 1000;

    private readonly ConcurrentDictionary<CultureInfo, NumberFormatter> _formatters = new();
    private readonly ConcurrentDictionary<string, NumberFormat> _parsed = new(StringComparer.Ordinal);

    public string Format(double value, string code, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (!double.IsFinite(value)) return string.Empty;
        var format = _parsed.GetOrAdd(code, parser.Parse);
        return _formatters.GetOrAdd(culture, key => new NumberFormatter(key, epochs.ToDate)).Format(CellValue.Number(value), format, UnboundedWidth).Text;
    }

    public string Shown(string canonical, CultureInfo culture) => Local(culture).Shown(canonical);

    public string Canonical(string shown, CultureInfo culture) => Local(culture).Canonical(shown);

    private LocalFormatCode Local(CultureInfo culture) => new(new FixedSpreadsheetLocale(culture), vocabulary);
}
