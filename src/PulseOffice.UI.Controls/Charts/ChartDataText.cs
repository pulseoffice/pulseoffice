using System.Globalization;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public interface IChartDataText
{
    ChartData? Parse(string text, CultureInfo culture);

    double? Number(string text, CultureInfo culture);

    string Shown(double value, CultureInfo culture);
}

public sealed class ChartDataText : IChartDataText
{
    public ChartData? Parse(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Where(line => line.Trim().Length > 0)
            .ToList();
        if (lines.Count < 2) return null;
        var separator = Separator(lines[0], culture);
        var rows = lines.Select(line => line.Split(separator).Select(cell => cell.Trim()).ToArray()).ToList();
        var columns = rows.Max(row => row.Length);
        if (columns < 2) return null;
        var names = Enumerable.Range(1, columns - 1).Select(column => column < rows[0].Length ? rows[0][column] : string.Empty).ToList();
        var body = rows.Skip(1).ToList();
        var series = names.Select((name, index) => new ChartSeries(name,
            [.. body.Select(row => index + 1 < row.Length && Number(row[index + 1], culture) is { } value ? value : double.NaN)])).ToList();
        return new ChartData([.. body.Select(row => row[0])], series);
    }

    public double? Number(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0) return null;
        if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, culture, out var local)) return local;
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariant) ? invariant : null;
    }

    public string Shown(double value, CultureInfo culture) =>
        double.IsNaN(value) ? string.Empty : value.ToString("G15", culture);

    private char Separator(string header, CultureInfo culture) =>
        header.Contains('\t', StringComparison.Ordinal) ? '\t'
        : header.Contains(';', StringComparison.Ordinal) ? ';'
        : culture.NumberFormat.NumberDecimalSeparator == "," ? ';' : ',';
}
