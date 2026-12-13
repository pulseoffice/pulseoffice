using System.Globalization;

namespace PulseOffice.Printing;

public sealed class ClusterAdvances
{
    public IReadOnlyList<double> Spread(string text, IReadOnlyCollection<(int Start, double Advance)> clusters)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(clusters);
        var advances = new double[text.Length];
        if (text.Length == 0) return advances;

        var widths = new SortedDictionary<int, double>();
        foreach (var (start, advance) in clusters)
        {
            var index = Math.Clamp(start, 0, text.Length - 1);
            widths[index] = widths.GetValueOrDefault(index) + advance;
        }

        var elements = StringInfo.ParseCombiningCharacters(text);
        var starts = widths.Keys.ToArray();
        for (var position = 0; position < starts.Length; position++)
        {
            var end = position + 1 < starts.Length ? starts[position + 1] : text.Length;
            var inside = elements.Where(element => element > starts[position] && element < end).Prepend(starts[position]).ToArray();
            foreach (var element in inside) advances[element] = widths[starts[position]] / inside.Length;
        }
        return advances;
    }
}
