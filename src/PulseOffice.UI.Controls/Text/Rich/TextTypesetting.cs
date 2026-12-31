using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Text.Rich;

namespace PulseOffice.UI.Controls.Text.Rich;

public sealed class RunText(TextFieldResolver resolver, ITextCultures cultures, IDocumentCapitals capitals, ICapitalLigatures ligatures)
{
    public RunText(TextFieldResolver resolver, ITextCultures cultures) : this(resolver, cultures, new DocumentCapitals(), new CapitalLigatures())
    {
    }

    public RunText() : this(new TextFieldResolver(), new TextCultures(), new DocumentCapitals(), new CapitalLigatures())
    {
    }

    public string Shown(TextRun run, TextFields fields)
    {
        var text = Resolved(run, fields);
        var letters = InPlace(run, text, Culture(run, fields));
        return Widened(run, text) is { Count: > 0 } wide ? Spread(letters, wide, (_, drawn) => drawn) : letters;
    }

    public string Aligned(TextRun run, TextFields fields)
    {
        var text = Resolved(run, fields);
        return Widened(run, text) is { Count: > 0 } wide ? Spread(text, wide, (letter, drawn) => new string(letter, drawn.Length)) : text;
    }

    public IEnumerable<int> Extras(TextRun run, TextFields fields)
    {
        var added = 0;
        foreach (var (index, letters) in Widened(run, Resolved(run, fields)))
            for (var extra = 1; extra < letters.Length; extra++)
                yield return index + ++added;
    }

    private string Spread(string text, IReadOnlyList<(int Index, string Letters)> wide, Func<char, string, string> written)
    {
        var spread = new System.Text.StringBuilder(text.Length + wide.Count);
        var from = 0;
        foreach (var (index, letters) in wide)
        {
            spread.Append(text, from, index - from).Append(written(text[index], letters));
            from = index + 1;
        }
        return spread.Append(text, from, text.Length - from).ToString();
    }

    private IReadOnlyList<(int Index, string Letters)> Widened(TextRun run, string text)
    {
        var spread = run.SmallCaps || run.Case == TextCase.Upper;
        if (!spread && run.Case != TextCase.Capitalize || !ligatures.Any(text)) return [];
        var wide = new List<(int Index, string Letters)>();
        for (var index = 0; index < text.Length; index++)
            if ((spread ? ligatures.Capitals(text[index]) : ligatures.Initial(text, index)) is { } letters) wide.Add((index, letters));
        return wide;
    }

    private string InPlace(TextRun run, string text, System.Globalization.CultureInfo culture)
    {
        if (run.SmallCaps) return string.Concat(text.Select(letter => capitals.Letter(letter, culture)));
        return run.Case switch
        {
            TextCase.Upper => text.ToUpper(culture),
            TextCase.Lower => text.ToLower(culture),
            TextCase.Capitalize => capitals.TitlesInPlace(text, culture),
            _ => text,
        };
    }

    public string Resolved(TextRun run, TextFields fields) => run.Field == TextFieldKind.None ? run.Text : resolver.Resolve(run, fields);

    public System.Globalization.CultureInfo Culture(TextRun? run, TextFields fields) => cultures.For(run?.Language, fields.Language);
}

public sealed class ParagraphTypesetter(ITextTheme theme, double scale)
{
    public const double PointToTwip = 20.0;

    public const double MinimumEm = 0.1;

    public const double MaximumEm = 30000;

    private const double DefaultPoints = 18;

    public Color Ink(TextParagraph paragraph) =>
        Color.FromUInt32(paragraph.Color ?? theme.Resolve(paragraph.ColorRole ?? ColorRole.Text));

    public string Font(TextParagraph paragraph) => paragraph.MajorFont ? theme.MajorFont : theme.MinorFont;

    public double Points(double size) => size * PointToTwip * scale;

    public double Em(double size)
    {
        var em = Points(double.IsNaN(size) ? DefaultPoints : size);
        return double.IsFinite(em) ? Math.Clamp(em, MinimumEm, MaximumEm) : MinimumEm;
    }

    public FormattedText Typeset(string content, TextParagraph paragraph, Color color, double maxWidth, System.Globalization.CultureInfo culture) =>
        new(content,
            culture,
            Flow(paragraph),
            new Typeface($"{Font(paragraph)}, Inter, Helvetica, Arial",
                paragraph.Italic ? FontStyle.Italic : FontStyle.Normal,
                paragraph.Bold ? FontWeight.SemiBold : FontWeight.Normal),
            Em(paragraph.FontSize),
            new SolidColorBrush(color))
        {
            MaxTextWidth = Math.Max(1, maxWidth),
            Trimming = TextTrimming.None,
            TextAlignment = paragraph.Align switch
            {
                TextAlign.Center => TextAlignment.Center,
                TextAlign.Right => TextAlignment.End,
                TextAlign.Justify => TextAlignment.Justify,
                _ => TextAlignment.Start,
            },
        };

    public FlowDirection Flow(TextParagraph paragraph) =>
        paragraph.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public bool RightToLeft(TextParagraph paragraph) => paragraph.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft;
}

public sealed class RunStyler(ITextTheme theme, ParagraphTypesetter typesetter, IAsianScriptRanges scripts, IHyperlinkAppearance links, IDocumentCapitals capitals)
{
    public RunStyler(ITextTheme theme, ParagraphTypesetter typesetter, IAsianScriptRanges scripts, IHyperlinkAppearance links) : this(theme, typesetter, scripts, links, new DocumentCapitals())
    {
    }

    public RunStyler(ITextTheme theme, ParagraphTypesetter typesetter) : this(theme, typesetter, new AsianScriptRanges(), new HyperlinkAppearance(), new DocumentCapitals())
    {
    }

    public void Apply(FormattedText formatted, string text, TextRun run, TextParagraph paragraph, int start, int length)
    {
        var baselineScale = run.Baseline == TextBaseline.Normal ? 1.0 : 0.66;
        formatted.SetFontSize(typesetter.Em((run.FontSize ?? paragraph.FontSize) * baselineScale), start, length);
        formatted.SetFontWeight(run.Bold ? FontWeight.SemiBold : FontWeight.Normal, start, length);
        formatted.SetFontStyle(run.Italic ? FontStyle.Italic : FontStyle.Normal, start, length);

        var family = run.Font ?? (run.MajorFont ? theme.MajorFont : theme.MinorFont);
        formatted.SetFontFamily(new FontFamily($"{family}, Inter, Helvetica, Arial"), start, length);
        if (run.AsianFont is { Length: > 0 } asian)
            foreach (var span in scripts.Split(text, start, length).Where(span => span.Asian))
                formatted.SetFontFamily(new FontFamily($"{asian}, {family}, Inter, Helvetica, Arial"), span.Start, span.Length);
        var ink = new SolidColorBrush(Color.FromUInt32(links.Ink(run, theme)));
        formatted.SetForegroundBrush(run.Outline ? Brushes.Transparent : ink, start, length);

        if (Decorations(run, run.Outline ? ink : null) is { Count: > 0 } decorations) formatted.SetTextDecorations(decorations, start, length);
    }

    public void ReduceSmallCapitals(FormattedText formatted, TextRun run, TextParagraph paragraph, string original, int runOffset, int start, int length)
    {
        if (!run.SmallCaps || run.Case == TextCase.Upper) return;
        var em = typesetter.Em((run.FontSize ?? paragraph.FontSize) * (run.Baseline == TextBaseline.Normal ? 1.0 : 0.66) * SmallCapitalScale);
        for (var index = 0; index < length; index++)
            if (runOffset + index < original.Length && char.IsLower(original[runOffset + index]) && !capitals.HasOneCase(original[runOffset + index])) formatted.SetFontSize(em, start + index, 1);
    }

    private const double SmallCapitalScale = 0.8;

    private TextDecorationCollection Decorations(TextRun run, IBrush? stroke)
    {
        var decorations = new TextDecorationCollection();
        if (links.Underlined(run)) decorations.Add(new TextDecoration { Location = TextDecorationLocation.Underline, Stroke = stroke });
        if (run.Strikethrough) decorations.Add(new TextDecoration { Location = TextDecorationLocation.Strikethrough, Stroke = stroke });
        if (run.Overline) decorations.Add(new TextDecoration { Location = TextDecorationLocation.Overline, Stroke = stroke });
        return decorations;
    }
}

public sealed class SpellingWaves
{
    private readonly IPen _ink = new Pen(new SolidColorBrush(Color.FromRgb(220, 38, 38)), 1.2);

    private readonly IPen _grammar = new Pen(new SolidColorBrush(Color.FromRgb(37, 99, 235)), 1.2);

    public void Paint(
        DrawingContext context, FormattedText formatted, Point origin, int offset,
        IReadOnlyList<PulseOffice.Text.Spelling.WordSpan> words, double scale)
    {
        foreach (var word in words)
        {
            if (formatted.SafeHighlight(origin, offset + word.Start, word.Length) is not { } area || area.Bounds.Width <= 0) continue;

            PaintWave(context, area.Bounds, scale);
        }
    }

    public void PaintWave(DrawingContext context, Rect bounds, double scale) => PaintWave(context, bounds, scale, false);

    public void PaintWave(DrawingContext context, Rect bounds, double scale, bool grammar)
    {
        var step = Math.Max(2.0, 60 * scale);
        var geometry = new StreamGeometry();
        using (var figure = geometry.Open())
        {
            var baseY = bounds.Bottom - step / 2;
            figure.BeginFigure(new Point(bounds.Left, baseY), false);
            var up = true;
            for (var x = bounds.Left + step; x <= bounds.Right + step / 2; x += step)
            {
                figure.LineTo(new Point(Math.Min(x, bounds.Right), up ? baseY - step / 2 : baseY));
                up = !up;
            }
            figure.EndFigure(false);
        }
        context.DrawGeometry(null, grammar ? _grammar : _ink, geometry);
    }
}

public sealed record TypesetSegment(FormattedText Text, double X, double Y, int Start, int End)
{
    public IReadOnlyList<UprightGlyph> Upright { get; init; } = [];
}

public sealed record TypesetBulletPicture(ListBulletPicture Picture, Rect Box)
{
    public double Drop { get; init; }
}

public sealed record TypesetLine(
    IReadOnlyList<TypesetSegment> Segments, FormattedText? Label, double LabelX, double Before, double After, int Offset, TextParagraph Paragraph)
{
    public TypesetBulletPicture? Picture { get; init; }

    public double LabelY { get; init; }

    public IReadOnlyList<int> Extras { get; init; } = [];

    public int ContentOf(int position)
    {
        var content = Offset + position;
        foreach (var extra in Extras)
        {
            if (extra > content) break;
            content++;
        }
        return content;
    }

    public int PositionOf(int content) => content - Offset - Extras.Count(extra => extra < content);

    public int CharacterAt(int content) => content - Extras.Count(extra => extra <= content);

    public IReadOnlyList<byte> Levels { get; init; } = [];

    public bool HasRightToLeft => Paragraph.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft || Levels.Count > 0;

    public bool RightToLeftAt(int content) =>
        content >= 0 && content < Levels.Count ? Levels[content] % 2 == 1 : Paragraph.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft;

    public double Height => Math.Max(Segments.Count == 0 ? 0 : Segments.Max(segment => segment.Y + segment.Text.Height), Picture?.Box.Bottom ?? 0);

    public double Advance => Before + Height * Paragraph.LineSpacing + After;
}

public sealed record TextFrameArea(Rect Inner, double Scale)
{
    public double Points(double points) => points * ParagraphTypesetter.PointToTwip * Scale;
}

public sealed class TextFrameGeometry
{
    public TextFrameArea Area(Rect bounds, TextFrame frame, double scale)
    {
        var insets = frame.Insets;
        var k = ParagraphTypesetter.PointToTwip * scale;
        var left = Math.Min(insets.Left * k, bounds.Width / 2);
        var right = Math.Min(insets.Right * k, bounds.Width / 2);
        var top = Math.Min(insets.Top * k, bounds.Height / 2);
        var bottom = Math.Min(insets.Bottom * k, bounds.Height / 2);
        return new TextFrameArea(new Rect(bounds.X + left, bounds.Y + top,
            Math.Max(1, bounds.Width - left - right), Math.Max(1, bounds.Height - top - bottom)), scale);
    }
}

public sealed class StyledParagraph(
    string content, int inline, IReadOnlyList<TextRun> runs, TextParagraph paragraph,
    ParagraphTypesetter typesetter, RunStyler styler, RunText runText, TextFields fields)
{
    public string Content => content;

    public IReadOnlyList<TextCluster> Cells { get; init; } = [];

    private readonly Dictionary<int, double?> _cellSizes = [];

    public PulseOffice.Text.Rich.Bidi.IBidiClasses Letters { get; init; } = new PulseOffice.Text.Rich.Bidi.UnicodeBidiClasses();

    private const string LeftToRightMark = "\u200E";

    public FormattedText Build(int start, int end, double maxWidth)
    {
        var piece = content[start..end];
        var closed = EndsRightToLeft(piece);
        var formatted = Styled(closed ? piece + LeftToRightMark : piece, start, end, maxWidth);
        if (closed) formatted.SetFontSize(ParagraphTypesetter.MinimumEm, piece.Length, 1);
        foreach (var cell in Cells)
            if (cell.Start >= start && cell.End <= end && CellSize(cell) is { } size)
                formatted.SetFontSize(size, cell.Start - start, cell.End - cell.Start);
        return formatted;
    }

    private bool EndsRightToLeft(string piece)
    {
        for (var index = piece.Length - 1; index >= 0; index--)
        {
            if (piece[index] < FirstRightToLeftLetter && char.IsLetter(piece[index])) return false;
            var kind = Letters.Of(piece[index]);
            if (kind is PulseOffice.Text.Rich.Bidi.BidiClass.R or PulseOffice.Text.Rich.Bidi.BidiClass.AL) return true;
            if (kind is PulseOffice.Text.Rich.Bidi.BidiClass.L) return false;
        }
        return false;
    }

    private const char FirstRightToLeftLetter = '\u0590';

    public FormattedText Glyph(int start, int end, IVerticalForms forms)
    {
        ArgumentNullException.ThrowIfNull(forms);
        return Styled(forms.Substitute(content[start..end]), start, end, double.PositiveInfinity);
    }

    private double? CellSize(TextCluster cell)
    {
        if (_cellSizes.TryGetValue(cell.Start, out var known)) return known;
        var glyph = Styled(content[cell.Start..cell.End], cell.Start, cell.End, double.PositiveInfinity);
        var advance = glyph.WidthIncludingTrailingWhitespace;
        var run = RunAt(cell.Start);
        double? size = advance > 0 && glyph.Height > advance
            ? typesetter.Em((run?.FontSize ?? paragraph.FontSize) * (run is null || run.Baseline == TextBaseline.Normal ? 1.0 : 0.66)) * glyph.Height / advance
            : null;
        _cellSizes[cell.Start] = size;
        return size;
    }

    private FormattedText Styled(string piece, int start, int end, double maxWidth)
    {
        var formatted = typesetter.Typeset(piece.Length == 0 ? " " : piece, paragraph, typesetter.Ink(paragraph), maxWidth, runText.Culture(RunAt(start), fields));
        if (double.IsPositiveInfinity(maxWidth)) formatted.TextAlignment = TextAlignment.Start;
        var position = inline;
        foreach (var run in runs)
        {
            var shown = runText.Shown(run, fields);
            if (shown.Length == 0) continue;
            var from = Math.Max(position, start);
            var to = Math.Min(position + shown.Length, end);
            if (to > from)
            {
                styler.Apply(formatted, piece, run, paragraph, from - start, to - from);
                if (run.SmallCaps && runText.Aligned(run, fields) is { } original && original.Length == shown.Length)
                    styler.ReduceSmallCapitals(formatted, run, paragraph, original, from - position, from - start, to - from);
            }
            position += shown.Length;
        }
        return formatted;
    }

    private TextRun? RunAt(int start)
    {
        var position = inline;
        foreach (var run in runs)
        {
            position += runText.Shown(run, fields).Length;
            if (position > start) return run;
        }
        return runs.Count > 0 ? runs[^1] : null;
    }
}

public readonly record struct ParagraphBand(double Left, double FirstLeft, double Right, double FirstRight, double Frame, bool Mirrored)
{
    public double Start => Mirrored ? Frame - Right : Left;

    public double FirstStart => Mirrored ? Frame - FirstRight : FirstLeft;

    public double Width => Math.Max(1, Right - Left);

    public double FirstWidth => Math.Max(1, FirstRight - FirstLeft);

    public double Physical(double start, double width) => Mirrored ? Frame - start - width : start;
}

public sealed class TextBlockTypesetter(
    ITextTheme theme, IListLabels labels, RunText runText, IFirstLineBreaker breaker, IParagraphLineBreaker lines, ILineJustifier justifier, ITabLayout tabs, IBulletPictureSizing pictures, PulseOffice.Text.Rich.Bidi.IBidiAlgorithm bidi)
{
    private const string PictureSpace = "\u2003";

    private const char FirstRightToLeftLetter = '\u0590';

    private readonly PulseOffice.Text.Rich.Bidi.AlignMirroring _aligns = new();
    private readonly PulseOffice.Text.Rich.Bidi.BidiReordering _reordering = new();
    private readonly EastAsianUprightText _eastAsian = new();
    private readonly VerticalForms _forms = new();
    private readonly UprightGlyphs _glyphs = new();

    public TextBlockTypesetter(ITextTheme theme, IListLabels labels, RunText runText)
        : this(theme, labels, runText, new FirstLineBreaker(), new ParagraphLineBreaker(), new LineJustifier(), new TabLayout(), new BulletPictureSizing(), new PulseOffice.Text.Rich.Bidi.BidiAlgorithm())
    {
    }

    public IReadOnlyList<TypesetLine> Typeset(
        IReadOnlyList<TextParagraph> paragraphs, TextFrameArea area, TextFields fields, double fontFactor, bool wrap = true, bool stacked = false, bool upright = false, bool broken = false)
    {
        var typesetter = new ParagraphTypesetter(theme, area.Scale * fontFactor);
        var styler = new RunStyler(theme, typesetter);
        var marks = labels.For(paragraphs);
        var result = new List<TypesetLine>(paragraphs.Count);

        for (var index = 0; index < paragraphs.Count; index++)
        {
            var paragraph = paragraphs[index];
            var startMargin = area.Points(paragraph.EffectiveMarginLeft);
            var endMargin = area.Points(paragraph.MarginRight ?? 0);
            var mirrored = typesetter.RightToLeft(paragraph);
            var margin = mirrored ? endMargin : startMargin;
            var indent = area.Points(paragraph.EffectiveIndent);
            var runs = paragraph.EffectiveRuns();
            var label = runs.All(run => runText.Shown(run, fields).Length == 0) ? string.Empty : marks[index];
            var picture = label.Length > 0 && paragraph is { Bullet: true, Numbered: false, BulletSymbol.Picture: { Data.Length: > 0 } chosen } ? chosen : null;
            var hanging = label.Length > 0 && indent < 0 && paragraph.Align is TextAlign.Left or TextAlign.Justify;
            var inline = label.Length > 0 && !hanging ? (picture is null ? label : PictureSpace) + "  " : string.Empty;
            var content = inline + string.Concat(runs.Select(run => runText.Shown(run, fields)));
            var styled = new StyledParagraph(content, inline.Length, runs, paragraph, typesetter, styler, runText, fields)
            {
                Cells = upright && !stacked ? _eastAsian.Clusters(content) : [],
            };

            var width = Math.Max(1, area.Inner.Width - (mirrored ? startMargin : endMargin));
            var labelText = hanging ? Labelled(label, paragraph, runs, typesetter, styler, fields) : null;
            var labelWidth = Math.Max(-indent, labelText?.WidthIncludingTrailingWhitespace ?? 0);
            if (labelText is not null) labelText.MaxTextWidth = Math.Max(1, labelWidth + 1);
            var lead = hanging ? labelText is not null && labelWidth > -indent ? labelWidth + indent + typesetter.Em(paragraph.FontSize) * OverflowingLabelGap : 0 : Math.Max(0, indent);
            var band = new ParagraphBand(margin, mirrored ? margin : margin + lead, width, mirrored ? width - lead : width, area.Inner.Width, mirrored);
            var levels = Levels(content, paragraph);
            var segments = stacked
                ? Stacked(styled, margin)
                : content.Contains('\t')
                ? Tabbed(styled, band, wrap, paragraph.TabStops, area)
                : !wrap
                    ? Unwrapped(styled, band, _aligns.Physical(paragraph.Align, paragraph.Direction))
                    : paragraph.Align == TextAlign.Justify
                        ? Justified(styled, band, levels)
                        : broken
                        ? Broken(styled, band)
                        : Wrapped(styled, band, lead);
            if (upright && !stacked) segments = Lifted(styled, segments);

            var labelX = hanging ? Math.Max(0, startMargin + indent) : startMargin + lead;
            var placed = picture is null ? null : Placed(picture, paragraph, runs, typesetter, styled.Build(0, Math.Min(1, content.Length), double.PositiveInfinity), segments.Count > 0 ? segments[0].Text.Baseline : 0, labelX);
            if (placed is not null) placed = placed with { Box = placed.Box.WithX(band.Physical(placed.Box.X, placed.Box.Width)) };
            if (placed is not null && placed.Drop > 0)
                segments = segments.Select(segment => segment with { Y = segment.Y + placed.Drop }).ToList();
            result.Add(new TypesetLine(segments, placed is null ? labelText : null, band.Physical(Math.Max(0, startMargin + indent), hanging ? labelWidth : 0),
                typesetter.Points(paragraph.SpaceBefore), typesetter.Points(paragraph.SpaceAfter) + 2 * area.Scale, inline.Length, paragraph)
            {
                Picture = placed,
                Levels = levels,
                Extras = Extras(runs, fields, inline.Length),
            });
        }

        return result;
    }

    private const double OverflowingLabelGap = 0.25;

    private IReadOnlyList<int> Extras(IReadOnlyList<TextRun> runs, TextFields fields, int position)
    {
        var extras = new List<int>();
        foreach (var run in runs)
        {
            extras.AddRange(runText.Extras(run, fields).Select(extra => position + extra));
            position += runText.Shown(run, fields).Length;
        }
        return extras;
    }

    private FormattedText Labelled(string label, TextParagraph paragraph, IReadOnlyList<TextRun> runs, ParagraphTypesetter typesetter, RunStyler styler, TextFields fields)
    {
        var text = typesetter.Typeset(label, paragraph with { Align = TextAlign.Left }, typesetter.Ink(paragraph), LabelBound, runText.Culture(runs.FirstOrDefault(), fields));
        if (runs.FirstOrDefault() is { } first)
            styler.Apply(text, label, Bulleted(first with { Underline = false, DoubleUnderline = false, Strikethrough = false, Outline = false, Hyperlink = null }, paragraph), paragraph, 0, label.Length);
        return text;
    }

    private const double LabelBound = 1_000_000;

    private IReadOnlyList<byte> Levels(string content, TextParagraph paragraph)
    {
        if (paragraph.Direction != PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft && content.All(letter => letter < FirstRightToLeftLetter)) return [];
        var levels = bidi.Resolve(content, paragraph.Direction ?? PulseOffice.Text.Rich.Bidi.TextDirection.LeftToRight).Levels;
        return levels.Any(level => level > 0) ? levels : [];
    }

    public double Height(IReadOnlyList<TypesetLine> lines) => lines.Sum(line => line.Advance);

    private IReadOnlyList<TypesetSegment> Lifted(StyledParagraph styled, IReadOnlyList<TypesetSegment> segments)
    {
        var clusters = styled.Cells;
        if (clusters.Count == 0) return segments;
        return [.. segments.Select(segment => segment with
        {
            Upright = _glyphs.Lift(segment.Text, segment.Start, segment.End - segment.Start, clusters, (from, to) => styled.Glyph(from, to, _forms)),
        })];
    }

    private TypesetBulletPicture Placed(ListBulletPicture picture, TextParagraph paragraph, IReadOnlyList<TextRun> runs, ParagraphTypesetter typesetter, FormattedText line, double baseline, double x)
    {
        var points = (runs.FirstOrDefault()?.FontSize ?? paragraph.FontSize) * (paragraph.BulletSymbol?.RelativeSize ?? 1);
        var sized = pictures.Size(picture, points);
        var width = typesetter.Points(sized.Width);
        var height = typesetter.Points(sized.Height);
        return height > baseline
            ? new TypesetBulletPicture(picture, new Rect(x, 0, width, height)) { Drop = height - baseline }
            : new TypesetBulletPicture(picture, new Rect(x, Math.Max(0, (line.Height - height) / 2), width, height));
    }

    private TextRun Bulleted(TextRun run, TextParagraph paragraph) =>
        paragraph is { Bullet: true, Numbered: false, BulletSymbol: { } symbol }
            ? run with { Color = symbol.Color ?? run.Color, FontSize = symbol.RelativeSize is { } scale ? run.FontSize * scale : run.FontSize }
            : run;

    private IReadOnlyList<TypesetSegment> Wrapped(StyledParagraph styled, ParagraphBand band, double lead)
    {
        var content = styled.Content;
        if (lead <= 0 || content.Length == 0)
            return [new TypesetSegment(styled.Build(0, content.Length, band.FirstWidth), band.FirstLeft, 0, 0, content.Length)];

        var split = breaker.Break(content, band.FirstWidth, end => styled.Build(0, end, double.PositiveInfinity).Width);
        var first = styled.Build(0, split.End, band.FirstWidth);
        if (split.Next >= content.Length)
            return [new TypesetSegment(first, band.FirstLeft, 0, 0, split.End)];

        var rest = styled.Build(split.Next, content.Length, band.Width);
        return
        [
            new TypesetSegment(first, band.FirstLeft, 0, 0, split.End),
            new TypesetSegment(rest, band.Left, first.Height, split.Next, content.Length),
        ];
    }

    private IReadOnlyList<TypesetSegment> Broken(StyledParagraph styled, ParagraphBand band)
    {
        var content = styled.Content;
        double Natural(int start, int end) => end <= start ? 0 : styled.Build(start, end, double.PositiveInfinity).Width;

        var segments = new List<TypesetSegment>();
        var y = 0.0;
        foreach (var line in lines.Break(content, band.FirstWidth, band.Width, Natural))
        {
            var end = line.Next > line.End && content[line.Next - 1] is '\n' or '\r' or '\v' or '\u2028' ? line.End : Math.Max(line.End, line.Next);
            var formatted = styled.Build(line.Start, end, (line.Start == 0 ? band.FirstWidth : band.Width) + 0.5);
            segments.Add(new TypesetSegment(formatted, line.Start == 0 ? band.FirstLeft : band.Left, y, line.Start, end));
            y += formatted.Height;
        }
        return segments;
    }

    private IReadOnlyList<TypesetSegment> Justified(StyledParagraph styled, ParagraphBand band, IReadOnlyList<byte> levels)
    {
        var content = styled.Content;
        double Natural(int start, int end) => end <= start ? 0 : styled.Build(start, end, double.PositiveInfinity).Width;
        double Advance(int start, int end) => end <= start ? 0 : styled.Build(start, end, double.PositiveInfinity).WidthIncludingTrailingWhitespace;

        var segments = new List<TypesetSegment>();
        var y = 0.0;
        foreach (var line in lines.Break(content, band.FirstWidth, band.Width, Natural))
        {
            var start = line.Start == 0 ? band.FirstStart : band.Start;
            var available = line.Start == 0 ? band.FirstWidth : band.Width;
            var spread = justifier.Spread(content, line, available, Advance);
            var placed = levels.Count == 0 ? [.. spread.Select(piece => start + piece.X)] : Reordered(content, spread, levels, start, band, Advance);
            var height = 0.0;
            for (var index = 0; index < spread.Count; index++)
            {
                var formatted = styled.Build(spread[index].Start, spread[index].End, double.PositiveInfinity);
                segments.Add(new TypesetSegment(formatted, placed[index], y, spread[index].Start, spread[index].End));
                height = Math.Max(height, formatted.Height);
            }
            y += height;
        }
        return segments;
    }

    private double[] Reordered(string content, IReadOnlyList<SpreadPiece> pieces, IReadOnlyList<byte> levels, double start, ParagraphBand band, Func<int, int, double> advance)
    {
        var words = new double[pieces.Count];
        var spaces = new double[pieces.Count];
        var items = new List<(int Piece, bool Gap, double Width, byte Level)>();
        for (var index = 0; index < pieces.Count; index++)
        {
            var piece = pieces[index];
            var end = piece.End;
            while (end > piece.Start && char.IsWhiteSpace(content[end - 1])) end--;
            words[index] = advance(piece.Start, end);
            spaces[index] = Math.Max(0, advance(piece.Start, piece.End) - words[index]);
            var following = index + 1 < pieces.Count ? Math.Max(0, pieces[index + 1].X - piece.X - words[index]) : 0;
            items.Add((index, false, words[index], levels[Math.Min(piece.Start, levels.Count - 1)]));
            if (following > 0) items.Add((index, true, following, levels[Math.Min(Math.Max(end, piece.Start), levels.Count - 1)]));
        }

        var x = band.Physical(start, band.Mirrored ? items.Sum(item => item.Width) : 0);
        var placed = new double[pieces.Count];
        foreach (var item in _reordering.VisualOrder([.. items.Select(item => item.Level)]).Select(index => items[index]))
        {
            if (!item.Gap) placed[item.Piece] = band.Mirrored ? x - spaces[item.Piece] : x;
            x += item.Width;
        }
        return placed;
    }

    private IReadOnlyList<TypesetSegment> Tabbed(StyledParagraph styled, ParagraphBand band, bool wrap, IReadOnlyList<TabStop>? stops, TextFrameArea area)
    {
        var content = styled.Content;
        var scaled = stops?.Select(stop => stop with { Position = area.Points(stop.Position) }).ToList();
        var interval = area.Points(TabLayout.DefaultIntervalPoints);
        double Natural(int start, int end) => end <= start ? 0 : styled.Build(start, end, double.PositiveInfinity).WidthIncludingTrailingWhitespace;
        double Expanded(int start, int end)
        {
            var placed = tabs.Place(content, start, end, band.Start, band.Start, scaled, interval, Natural);
            return placed.Count == 0 ? 0 : placed[^1].X + Natural(placed[^1].Start, placed[^1].End) - band.Start;
        }

        var broken = wrap
            ? lines.Break(content, band.FirstWidth, band.Width, Expanded)
            : [new BrokenLine(0, content.Length, content.Length, true)];
        var segments = new List<TypesetSegment>();
        var y = 0.0;
        foreach (var line in broken)
        {
            var height = styled.Build(line.Start, line.Start, double.PositiveInfinity).Height;
            foreach (var piece in tabs.Place(content, line.Start, line.End, band.Start, line.Start == 0 ? band.FirstStart : band.Start, scaled, interval, Natural))
            {
                var formatted = styled.Build(piece.Start, piece.End, double.PositiveInfinity);
                var width = piece.End > piece.Start ? formatted.WidthIncludingTrailingWhitespace : 0;
                segments.Add(new TypesetSegment(formatted, band.Physical(piece.X, width), y, piece.Start, piece.End));
                height = Math.Max(height, formatted.Height);
            }
            y += height;
        }
        return segments;
    }

    private IReadOnlyList<TypesetSegment> Stacked(StyledParagraph styled, double margin)
    {
        var content = styled.Content;
        if (content.Length == 0) return [new TypesetSegment(styled.Build(0, 0, double.PositiveInfinity), margin, 0, 0, 0)];

        var starts = System.Globalization.StringInfo.ParseCombiningCharacters(content);
        var pieces = new List<(FormattedText Text, int Start, int End)>(starts.Length);
        for (var index = 0; index < starts.Length; index++)
        {
            var end = index + 1 < starts.Length ? starts[index + 1] : content.Length;
            pieces.Add((styled.Build(starts[index], end, double.PositiveInfinity), starts[index], end));
        }

        var widest = pieces.Max(piece => piece.Text.WidthIncludingTrailingWhitespace);
        var segments = new List<TypesetSegment>(pieces.Count);
        var y = 0.0;
        foreach (var (text, start, end) in pieces)
        {
            segments.Add(new TypesetSegment(text, margin + (widest - text.WidthIncludingTrailingWhitespace) / 2, y, start, end));
            y += text.Height;
        }
        return segments;
    }

    private IReadOnlyList<TypesetSegment> Unwrapped(StyledParagraph styled, ParagraphBand band, TextAlign align)
    {
        var formatted = styled.Build(0, styled.Content.Length, double.PositiveInfinity);
        var natural = Math.Max(1, formatted.WidthIncludingTrailingWhitespace);
        formatted.MaxTextWidth = natural + 1;
        var free = band.FirstRight - band.FirstLeft - natural;
        var x = band.FirstLeft + align switch
        {
            TextAlign.Center => free / 2,
            TextAlign.Right => free,
            _ => 0,
        };
        return [new TypesetSegment(formatted, x, 0, 0, styled.Content.Length)];
    }
}

public sealed class TextFramePlacement
{
    public IReadOnlyList<double> Tops(IReadOnlyList<TypesetLine> lines, TextFrameArea area, TextAnchor anchor, double height)
    {
        var free = area.Inner.Height - height;
        var gap = anchor == TextAnchor.Justified && lines.Count > 1 && free > 0 ? free / (lines.Count - 1) : 0;
        var y = area.Inner.Y + anchor switch
        {
            TextAnchor.Middle => free / 2,
            TextAnchor.Bottom => free,
            TextAnchor.Justified when lines.Count <= 1 => free / 2,
            _ => 0,
        };

        var tops = new List<double>(lines.Count);
        foreach (var line in lines)
        {
            y += line.Before;
            tops.Add(y);
            y += line.Height * line.Paragraph.LineSpacing + line.After + gap;
        }
        return tops;
    }
}

public interface ITextFrameMeasure
{
    double Height(RichText text, double width, ITextTheme theme, TextFields fields);
}

public sealed class TextFrameMeasure(IListLabels labels) : ITextFrameMeasure
{
    private readonly RunText _runText = new();

    public double Height(RichText text, double width, ITextTheme theme, TextFields fields)
    {
        var frame = text.Frame;
        var inner = Math.Max(1, width - frame.Insets.Horizontal * ParagraphTypesetter.PointToTwip);
        var area = new TextFrameArea(new Rect(0, 0, inner, double.MaxValue / 4), 1.0);
        var block = new TextBlockTypesetter(theme, labels, _runText);
        var paragraphs = text.Paragraphs.Count > 0 ? text.Paragraphs : [new TextParagraph(string.Empty)];
        var lines = block.Typeset(paragraphs, area, fields, 1.0, frame.WordWrap);
        return block.Height(lines) + frame.Insets.Vertical * ParagraphTypesetter.PointToTwip;
    }
}

