using System.Globalization;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Foundation.Text;
using PulseOffice.Text.Redaction;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout.Inline;

public sealed record TypesetSpan(int Start, int End, FontKey Font)
{
    public FontKey LineFont { get; init; } = Font;
}

public sealed record TypesetRun(string Text, IReadOnlyList<TypesetSpan> Spans, double[] Advances)
{
    public double[]? TurnedAdvances { get; init; }
}

public interface ITextCaseMapping
{
    string Map(string text, TextCase textCase, string? language);

    char? SmallCapital(char letter, string? language);
}

public sealed class TextCaseMapping(IDocumentCapitals capitals) : ITextCaseMapping
{
    public TextCaseMapping() : this(new DocumentCapitals())
    {
    }

    public string Map(string text, TextCase textCase, string? language)
    {
        if (textCase == TextCase.None || text.Length == 0) return text;
        var culture = Culture(language);
        var characters = text.ToCharArray();
        for (var i = 0; i < characters.Length; i++)
        {
            var character = characters[i];
            characters[i] = textCase switch
            {
                TextCase.Upper => char.ToUpper(character, culture),
                TextCase.Lower => char.ToLower(character, culture),
                _ => StartsWord(text, i) ? capitals.Letter(character, culture) : character,
            };
        }
        return new string(characters);
    }

    public char? SmallCapital(char letter, string? language) =>
        char.IsLower(letter) && !capitals.HasOneCase(letter) ? capitals.Letter(letter, Culture(language)) : null;

    private bool StartsWord(string text, int index) =>
        char.IsLetter(text[index]) && (index == 0 || !char.IsLetterOrDigit(text[index - 1]) && text[index - 1] != '\'' && text[index - 1] != '’');

    private CultureInfo Culture(string? language)
    {
        if (string.IsNullOrEmpty(language)) return CultureInfo.InvariantCulture;
        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}

public interface IRunTypesetter
{
    TypesetRun Typeset(TextRun run, FontKey font);
}

public sealed class RunTypesetter(
    ITextMeasurer measurer, ITextCaseMapping cases, LayoutOptions options, IAsianScriptRanges scripts, IGlyphCoverage coverage, IFontFallback fallback) : IRunTypesetter
{
    public TypesetRun Typeset(TextRun run, FontKey font)
    {
        var text = cases.Map(run.Text, run.Case ?? TextCase.None, run.Language);
        IReadOnlyList<TypesetSpan> spans = run.SmallCaps ? SmallCapitals(run.Text, ref text, font, run.Language) : [new TypesetSpan(0, text.Length, font)];
        if (run.AsianFont is { Length: > 0 } asian) spans = Asian(spans, text, asian);
        spans = Covered(spans, text);
        var advances = new double[text.Length];
        foreach (var span in spans)
        {
            var measured = measurer.Advances(span.Font, text[span.Start..span.End]);
            for (var i = 0; i < measured.Count; i++) advances[span.Start + i] = measured[i];
        }
        var turned = Adjust(run, text, advances, font);
        return new TypesetRun(text, spans, advances) { TurnedAdvances = turned };
    }

    private IReadOnlyList<TypesetSpan> Covered(IReadOnlyList<TypesetSpan> spans, string text)
    {
        var result = new List<TypesetSpan>(spans.Count);
        foreach (var span in spans)
        {
            var part = text[span.Start..span.End];
            var missing = coverage.Missing(span.Font, part);
            if (!missing.Contains(true))
            {
                result.Add(span);
                continue;
            }
            var start = 0;
            var current = span.Font;
            var line = span.Font;
            for (var i = 0; i < part.Length; i++)
            {
                if (char.IsLowSurrogate(part[i])) continue;
                var font = Font(part, i, missing[i], span.Font, current);
                var lined = part[i] == TextRedactor.MaskGlyph ? span.Font : font;
                if (font == current && lined == line) continue;
                if (i > start) result.Add(new TypesetSpan(span.Start + start, span.Start + i, current) { LineFont = line });
                start = i;
                current = font;
                line = lined;
            }
            result.Add(new TypesetSpan(span.Start + start, span.End, current) { LineFont = line });
        }
        return result;
    }

    private FontKey Font(string text, int index, bool missing, FontKey own, FontKey current)
    {
        var character = text[index];
        if (CharUnicodeInfo.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark) return current;
        if (char.IsWhiteSpace(character) && current != own) return Pictographic(text, index) ? own : current;
        if (!missing) return own;
        var codePoint = char.IsHighSurrogate(character) && index + 1 < text.Length ? char.ConvertToUtf32(character, text[index + 1]) : character;
        return fallback.FamilyFor(codePoint, own) is { Length: > 0 } family ? own with { Family = family } : own;
    }

    private bool Pictographic(string text, int space)
    {
        var before = space - 1;
        if (before >= 0 && char.IsLowSurrogate(text[before])) before--;
        return before >= 0 && char.IsHighSurrogate(text[before]) && before + 1 < text.Length
            && char.ConvertToUtf32(text[before], text[before + 1]) is >= 0x1F000 and <= 0x1FAFF;
    }

    private IReadOnlyList<TypesetSpan> Asian(IReadOnlyList<TypesetSpan> spans, string text, string asian) =>
        spans.SelectMany(span => scripts.Split(text, span.Start, span.End - span.Start)
            .Select(part => new TypesetSpan(part.Start, part.Start + part.Length, part.Asian ? span.Font with { Family = asian } : span.Font)))
            .ToList();

    private IReadOnlyList<TypesetSpan> SmallCapitals(string source, ref string text, FontKey font, string? language)
    {
        var characters = text.ToCharArray();
        var spans = new List<TypesetSpan>();
        var small = font.Scaled(options.SmallCapsScale);
        var start = 0;
        bool? lowered = null;
        for (var i = 0; i < characters.Length; i++)
        {
            var capital = char.IsLower(source[i]) ? cases.SmallCapital(characters[i], language) : null;
            var lower = capital is not null;
            characters[i] = capital ?? characters[i];
            if (lowered is { } previous && previous != lower)
            {
                spans.Add(new TypesetSpan(start, i, previous ? small : font));
                start = i;
            }
            lowered = lower;
        }
        spans.Add(new TypesetSpan(start, characters.Length, lowered == true ? small : font));
        text = new string(characters);
        return spans;
    }

    private double[]? Adjust(TextRun run, string text, double[] advances, FontKey font)
    {
        if (run.Hidden == true)
        {
            Array.Clear(advances);
            return null;
        }
        var scale = run.ScaleWidth is { } percent && percent > 0 ? percent / 100 : 1;
        var spacing = run.LetterSpacing ?? 0;
        if (scale != 1 || spacing != 0)
            for (var i = 0; i < advances.Length; i++)
            {
                if (char.IsLowSurrogate(text[i]) || text[i] is '­' or '​' or '\t') continue;
                advances[i] = Math.Max(0, advances[i] * scale + spacing);
            }
        if (run.Rotation is not (90 or 270)) return null;
        var natural = (double[])advances.Clone();
        var metrics = measurer.Metrics(font);
        Upright(text, advances, metrics.Ascent + metrics.Descent);
        return natural;
    }

    private void Upright(string text, double[] advances, double lineHeight)
    {
        var counted = Enumerable.Range(0, advances.Length).Count(i => !char.IsLowSurrogate(text[i]));
        for (var i = 0; i < advances.Length; i++)
            advances[i] = char.IsLowSurrogate(text[i]) || counted == 0 ? 0 : lineHeight / counted;
    }
}
