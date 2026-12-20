using System.Globalization;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Charts;

public interface IDelimitedChartData
{
    ChartData Read(byte[] data, string fileName, string path);
}

public sealed class DelimitedChartData(IDelimitedText delimited) : IDelimitedChartData
{
    public ChartData Read(byte[] data, string fileName, string path)
    {
        ArgumentNullException.ThrowIfNull(data);
        var text = System.Text.Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
        var separator = string.Equals(Path.GetExtension(fileName), ".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' : delimited.GuessSeparator(text) ?? ',';
        using var reader = new StringReader(text);
        var lines = delimited.Read(reader, new DelimitedFormat { Separator = separator })
            .Where(line => line.Any(cell => cell.Trim().Length > 0))
            .ToList();
        if (lines.Count < 2 || lines[0].Count < 2)
            throw new ArgumentException($"'{path}' needs a header line and at least one data line, with categories in the first column and one column per series.", nameof(path));
        var names = lines[0].Skip(1).Select(name => name.Trim()).ToList();
        var series = names.Select((name, index) => new ChartSeries(name, [.. lines.Skip(1).Select((line, row) => Value(line, index + 1, row + 2, path))])).ToList();
        return new ChartData([.. lines.Skip(1).Select(line => line[0].Trim())], series);
    }

    private double Value(IReadOnlyList<string> line, int column, int row, string path)
    {
        var cell = column < line.Count ? line[column].Trim() : string.Empty;
        if (cell.Length == 0) return double.NaN;
        return double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"Line {row}, column {column + 1} of '{path}' is '{cell}', not a number with a decimal point.", nameof(path));
    }
}
