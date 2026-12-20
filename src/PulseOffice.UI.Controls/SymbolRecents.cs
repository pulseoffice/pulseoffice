namespace PulseOffice.UI.Controls;

public interface ISymbolRecents
{
    IReadOnlyList<string> All { get; }

    void Remember(string glyph);
}

public sealed class SymbolRecents(Services.IRibbonMemory? memory = null) : ISymbolRecents
{
    public const string MemoryKey = "symbol.recents";

    private const int Capacity = 24;

    private const char Separator = '\u001F';

    private List<string>? _glyphs;

    public IReadOnlyList<string> All => Glyphs();

    public void Remember(string glyph)
    {
        if (string.IsNullOrEmpty(glyph) || glyph.Contains(Separator)) return;
        var glyphs = Glyphs();
        glyphs.Remove(glyph);
        glyphs.Insert(0, glyph);
        if (glyphs.Count > Capacity) glyphs.RemoveAt(glyphs.Count - 1);
        memory?.Remember(MemoryKey, string.Join(Separator, glyphs));
    }

    private List<string> Glyphs() =>
        _glyphs ??= [.. (memory?.Recall(MemoryKey, null) ?? string.Empty).Split(Separator, StringSplitOptions.RemoveEmptyEntries).Take(Capacity)];
}
