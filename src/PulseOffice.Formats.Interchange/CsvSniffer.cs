using System.Globalization;
using System.Text;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Formats.Interchange;

public interface ICsvSniffer
{
    CsvOptions Sniff(string sample, CsvOptions baseline);
}

public sealed class CsvSniffer(IDelimitedText delimited, ICsvNumberParser numbers) : ICsvSniffer
{
    public CsvSniffer(IDelimitedText delimited) : this(delimited, new CsvNumberParser())
    {
    }

    private const string DecimalComma = ",";

    private readonly CultureInfo _pointGroups = CultureInfo.GetCultureInfo("it-IT");

    private readonly CultureInfo _spaceGroups = CultureInfo.GetCultureInfo("fr-FR");

    public CsvOptions Sniff(string sample, CsvOptions baseline)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(baseline);

        var separator = delimited.GuessSeparator(sample) ?? baseline.Delimiter.Separator;
        var format = baseline.Delimiter with { Separator = separator };

        var rows = Rows(sample, format);
        var culture = BestCulture(rows, baseline.Culture);

        return baseline with { Delimiter = format, Culture = culture ?? baseline.Culture, CultureAssumed = culture is null };
    }

    private List<IReadOnlyList<string>> Rows(string sample, DelimitedFormat format)
    {
        using var reader = new StringReader(sample);
        return [.. delimited.Read(reader, format).Take(20)];
    }

    private CultureInfo? BestCulture(List<IReadOnlyList<string>> rows, CultureInfo fallback)
    {
        var fields = rows
            .SelectMany(row => row)
            .Select(field => field.Trim())
            .Where(field => field.Length > 0 && field.Any(char.IsAsciiDigit))
            .ToList();

        if (fields.Count == 0) return null;

        var point = Score(fields, CultureInfo.InvariantCulture);
        var commas = DecimalCommas(fallback)
            .Select(culture => (Culture: culture, Score: Score(fields, culture)))
            .MaxBy(candidate => candidate.Score);
        if (point == commas.Score) return null;
        return point > commas.Score ? CultureInfo.InvariantCulture : commas.Culture;
    }

    private IEnumerable<CultureInfo> DecimalCommas(CultureInfo fallback) =>
        fallback.NumberFormat.NumberDecimalSeparator == DecimalComma ? [fallback, _pointGroups, _spaceGroups] : [_pointGroups, _spaceGroups];

    private int Score(List<string> fields, CultureInfo culture)
    {
        var separators = new StringBuilder(culture.NumberFormat.NumberDecimalSeparator)
            .Append(culture.NumberFormat.NumberGroupSeparator)
            .ToString();

        var score = 0;

        foreach (var field in fields)
        {
            if (!numbers.TryParse(field, culture, out _)) continue;

            score += field.IndexOfAny([.. separators]) >= 0 ? 2 : 1;
        }

        return score;
    }
}
