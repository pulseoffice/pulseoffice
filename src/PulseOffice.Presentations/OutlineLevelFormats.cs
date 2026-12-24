using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IOutlineLevelFormats
{
    int LevelCount { get; }

    double SizeFactor(int level);

    string Glyph(int level);

    double MarginPoints(int level);

    double IndentPoints(int level);

    TextParagraph AtLevel(TextParagraph paragraph, int level);
}

public sealed class OutlineLevelFormats : IOutlineLevelFormats
{
    private static readonly double[] Factors = [1.0, 0.875, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75];

    private static readonly string[] Glyphs = ["•", "–", "•", "–", "»", "•", "–", "•", "–"];

    public int LevelCount => Factors.Length;

    public double SizeFactor(int level) => Factors[Clamp(level)];

    public string Glyph(int level) => Glyphs[Clamp(level)];

    public double MarginPoints(int level) => Clamp(level) * TextParagraph.LevelStepPoints + TextParagraph.BulletHangingPoints;

    public double IndentPoints(int level) => -TextParagraph.BulletHangingPoints;

    public TextParagraph AtLevel(TextParagraph paragraph, int level)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        var target = Clamp(level);
        var from = Clamp(paragraph.BulletLevel);
        var size = Math.Round(paragraph.FontSize / SizeFactor(from) * SizeFactor(target) * 2) / 2;
        var oldSize = paragraph.FontSize;
        return paragraph with
        {
            BulletLevel = target,
            FontSize = size,
            MarginLeft = null,
            Indent = null,
            BulletSymbol = paragraph.BulletSymbol is null || Glyphs.Contains(paragraph.BulletSymbol.Character)
                ? paragraph.Bullet && !paragraph.Numbered ? new BulletSymbol(Glyph(target)) { Font = paragraph.BulletSymbol?.Font, Color = paragraph.BulletSymbol?.Color, RelativeSize = paragraph.BulletSymbol?.RelativeSize } : paragraph.BulletSymbol
                : paragraph.BulletSymbol,
            Runs = [.. paragraph.Runs.Select(run => run.FontSize is { } own && Math.Abs(own - oldSize) < 0.01 ? run with { FontSize = size } : run)],
        };
    }

    private int Clamp(int level) => Math.Clamp(level, 0, Factors.Length - 1);
}
