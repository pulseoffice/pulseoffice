using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Formats.Interchange;

public sealed record CsvQuoting(bool All, bool Texts);

public interface ICsvQuotingDetector
{
    CsvQuoting Detect(string sample, CsvOptions options, bool cut);
}

public sealed class CsvQuotingDetector(IDelimitedText delimited, ICsvValueReader values) : ICsvQuotingDetector
{
    private const int SampledRows = 20;

    private readonly CsvQuoting _needed = new(false, false);

    public CsvQuoting Detect(string sample, CsvOptions options, bool cut)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Delimiter.Quote is null) return _needed;

        var text = sample.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        using var reader = new StringReader(text);
        var rows = delimited.Read(reader, options.Delimiter).Take(SampledRows + 1).ToList();
        if (cut || rows.Count > SampledRows) rows = [.. rows.SkipLast(1)];
        if (rows.Count == 0 || Matches(_needed)) return _needed;

        return Matches(new CsvQuoting(true, false)) ? new CsvQuoting(true, false)
            : Matches(new CsvQuoting(false, true)) ? new CsvQuoting(false, true)
            : _needed;

        bool Matches(CsvQuoting quoting) => text.StartsWith(string.Join('\n', rows.Select(row => delimited.JoinLine(row,
            options.Delimiter with { AlwaysQuote = quoting.All }, index => quoting.Texts && IsText(row[index], options)))), StringComparison.Ordinal);
    }

    private bool IsText(string field, CsvOptions options) => values.Interpret(field, options).Value.Kind == ValueKind.Text;
}
