namespace PulseOffice.UI.Controls;

public interface ISymbolRecents
{
    IReadOnlyList<string> All { get; }

    void Remember(string glyph);
}

public sealed class SymbolRecents : ISymbolRecents
{
    private const int Capacity = 24;

    private readonly List<string> _glyphs = [];

    public IReadOnlyList<string> All => _glyphs;

    public void Remember(string glyph)
    {
        if (string.IsNullOrEmpty(glyph)) return;
        _glyphs.Remove(glyph);
        _glyphs.Insert(0, glyph);
        if (_glyphs.Count > Capacity) _glyphs.RemoveAt(_glyphs.Count - 1);
    }
}
