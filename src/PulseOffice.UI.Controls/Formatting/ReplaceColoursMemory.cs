using PulseOffice.Drawing.Assets;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ReplaceColoursMemory
{
    private Remembered? _last;

    public sealed record Entry(string Source, double Tolerance, string Replacement, bool Transparent);

    public sealed record Remembered(string Identity, RasterImageObject Original, ReadOnlyMemory<byte> Produced, IReadOnlyList<Entry> Entries);

    public void Remember(string identity, RasterImageObject original, ReadOnlyMemory<byte> produced, IReadOnlyList<Entry> entries) =>
        _last = new Remembered(identity, original, produced, entries);

    public Remembered? Recall(IFormatTarget target)
    {
        if (_last is not { } last) return null;
        if (last.Identity == target.Identity && target.Content is RasterImageObject image && image.Data.Span.SequenceEqual(last.Produced.Span)) return last;
        _last = null;
        return null;
    }
}
