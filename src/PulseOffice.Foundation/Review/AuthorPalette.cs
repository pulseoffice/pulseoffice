namespace PulseOffice.Foundation.Review;

public interface IAuthorPalette
{
    IReadOnlyDictionary<string, uint> For(IEnumerable<string> authors);
}

public sealed class AuthorPalette : IAuthorPalette
{
    private readonly uint[] _colors =
    [
        0xFFC69200, 0xFF0646A2, 0xFF579D1C, 0xFF692B9D, 0xFFC5000B,
        0xFF008080, 0xFF8C8400, 0xFF35556B, 0xFFD17600,
    ];

    private readonly Dictionary<string, uint> _assigned = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public IReadOnlyDictionary<string, uint> For(IEnumerable<string> authors)
    {
        var colors = new Dictionary<string, uint>(StringComparer.Ordinal);
        lock (_gate)
        {
            foreach (var author in authors)
            {
                if (colors.ContainsKey(author)) continue;
                if (!_assigned.TryGetValue(author, out var color))
                {
                    color = _colors[_assigned.Count % _colors.Length];
                    _assigned[author] = color;
                }
                colors[author] = color;
            }
        }
        return colors;
    }
}
