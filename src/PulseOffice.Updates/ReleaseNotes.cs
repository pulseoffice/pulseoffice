using System.Text;
using System.Text.RegularExpressions;

namespace PulseOffice.Updates;

public enum ReleaseNotesBlockKind
{
    Heading,
    Bullet,
    Paragraph,
}

public sealed record ReleaseNotesSpan(string Text, bool Bold);

public sealed record ReleaseNotesBlock(ReleaseNotesBlockKind Kind, IReadOnlyList<ReleaseNotesSpan> Spans)
{
    public string Text => string.Concat(Spans.Select(span => span.Text));
}

public interface IReleaseNotesParser
{
    IReadOnlyList<ReleaseNotesBlock> Parse(string markdown);
}

public sealed partial class ReleaseNotesParser : IReleaseNotesParser
{
    public IReadOnlyList<ReleaseNotesBlock> Parse(string markdown)
    {
        var blocks = new List<ReleaseNotesBlock>();
        var paragraph = new StringBuilder();

        void Flush()
        {
            if (paragraph.Length == 0) return;
            blocks.Add(new ReleaseNotesBlock(ReleaseNotesBlockKind.Paragraph, Spans(paragraph.ToString())));
            paragraph.Clear();
        }

        foreach (var raw in (markdown ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || HorizontalRule().IsMatch(line))
            {
                Flush();
                continue;
            }

            if (Heading().Match(line) is { Success: true } heading)
            {
                Flush();
                blocks.Add(new ReleaseNotesBlock(ReleaseNotesBlockKind.Heading, Spans(heading.Groups[1].Value)));
                continue;
            }

            if (Bullet().Match(line) is { Success: true } bullet)
            {
                Flush();
                blocks.Add(new ReleaseNotesBlock(ReleaseNotesBlockKind.Bullet, Spans(bullet.Groups[1].Value)));
                continue;
            }

            if (paragraph.Length > 0) paragraph.Append(' ');
            paragraph.Append(line);
        }

        Flush();
        return blocks;
    }

    private static List<ReleaseNotesSpan> Spans(string text)
    {
        var plain = AngleLink().Replace(Link().Replace(text, "$1"), "$1");
        var spans = new List<ReleaseNotesSpan>();
        var parts = Strong().Split(plain);
        for (var i = 0; i < parts.Length; i++)
        {
            var part = Emphasis().Replace(parts[i], "$1").Replace("`", string.Empty, StringComparison.Ordinal);
            if (part.Length > 0) spans.Add(new ReleaseNotesSpan(part, i % 2 == 1));
        }

        return spans;
    }

    [GeneratedRegex(@"^#{1,6}\s+(.*?)\s*#*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?:[-*+]|\d+[.)])\s+(.*)$")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^(?:-{3,}|\*{3,}|_{3,})$")]
    private static partial Regex HorizontalRule();

    [GeneratedRegex(@"!?\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"<(https?://[^>]+)>")]
    private static partial Regex AngleLink();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Strong();

    [GeneratedRegex(@"(?<![\w*])[*_]([^*_]+)[*_](?![\w*])")]
    private static partial Regex Emphasis();
}
