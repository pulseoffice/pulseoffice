namespace PulseOffice.Documents.UI.Commands;

public interface IFolioToolOptions
{
    int HyphenationLength { get; set; }

    int AbstractLevels { get; set; }

    int AbstractParagraphs { get; set; }

    int TitlePageCount { get; set; }

    string? TitlePageStyle { get; set; }

    bool TitlePageRestart { get; set; }

    int TitlePageStart { get; set; }
}

public sealed class FolioToolOptions : IFolioToolOptions
{
    private int _hyphenationLength = 7;
    private int _abstractLevels = 3;
    private int _abstractParagraphs = 1;
    private int _titlePageCount = 1;
    private int _titlePageStart = 1;

    public int HyphenationLength { get => _hyphenationLength; set => _hyphenationLength = Math.Clamp(value, 4, 30); }

    public int AbstractLevels { get => _abstractLevels; set => _abstractLevels = Math.Clamp(value, 1, 10); }

    public int AbstractParagraphs { get => _abstractParagraphs; set => _abstractParagraphs = Math.Clamp(value, 0, 20); }

    public int TitlePageCount { get => _titlePageCount; set => _titlePageCount = Math.Clamp(value, 1, 20); }

    public string? TitlePageStyle { get; set; }

    public bool TitlePageRestart { get; set; }

    public int TitlePageStart { get => _titlePageStart; set => _titlePageStart = Math.Clamp(value, 0, 9999); }
}
