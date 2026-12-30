using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace PulseOffice.Text.Spelling;

internal sealed class SmartQuoteRule(IQuotationMarks marks) : AutoCorrectRule
{
    private readonly LinkAreas _links = new();

    public override bool Enabled(AutoCorrectOptions options) => options.SmartQuotes;

    public override string Apply(string text, CorrectionLanguage language) =>
        text.AsSpan().IndexOfAny('"', '\'') < 0 && !text.Contains(QuotationPass.NarrowSpace)
            ? text
            : new QuotationPass(text, marks.For(language.Tag), _links.Of(text)).Run();
}

internal sealed class QuotationPass(string text, LanguageQuotationMarks marks, IReadOnlyList<WordSpan> links)
{
    public const char NarrowSpace = '\u202F';

    private const char Straight = '"';
    private const char StraightSingle = '\'';
    private const string SingleMarks = "\u2018\u2019\u201A\u2039\u203A";

    private static readonly FrozenDictionary<char, char> UsualClosings = new Dictionary<char, char>
    {
        ['\u201C'] = '\u201D',
        ['\u201E'] = '\u201C',
        ['\u2018'] = '\u2019',
        ['\u201A'] = '\u2018',
        ['\u00AB'] = '\u00BB',
        ['\u00BB'] = '\u00AB',
        ['\u2039'] = '\u203A',
        ['\u300C'] = '\u300D',
        ['\u300E'] = '\u300F',
    }.ToFrozenDictionary();

    private readonly StringBuilder _written = new(text.Length + 4);
    private readonly List<OpenQuotation> _open = [];

    private readonly record struct OpenQuotation(QuotationPair Pair, bool Single);

    public string Run()
    {
        for (var index = 0; index < text.Length; index++)
            switch (text[index])
            {
                case Straight:
                    if (Double(index)) index++;
                    break;
                case StraightSingle:
                    Single(index);
                    break;
                case ' ' when marks.Spaced && AfterSpacedOpening():
                    break;
                default:
                    Existing(index);
                    break;
            }
        return _written.ToString();
    }

    private bool Double(int index)
    {
        if (marks.KeepsMarksInsideWords && IsWord(Before(index)) && (IsWord(After(index)) || Innermost(false) < 0))
        {
            _written.Append(Straight);
            return false;
        }

        var open = Innermost(false);
        if (open >= 0 ? ReopensAt(index, _open[open].Pair) : OpensAt(index))
        {
            _written.Append(marks.Double.Open);
            _open.Add(new OpenQuotation(marks.Double, false));
            if (!marks.Spaced) return false;
            _written.Append(NarrowSpace);
            return After(index) == ' ';
        }

        if (open < 0 && Before(index) is { } previous && char.IsDigit(previous))
        {
            _written.Append(Straight);
            return false;
        }

        var closing = open >= 0 ? _open[open].Pair.Close : marks.Double.Close;
        if (open >= 0) _open.RemoveRange(open, _open.Count - open);
        if (marks.Spaced && closing == marks.Double.Close) SpaceBeforeClosing();
        _written.Append(closing);
        return false;
    }

    private bool OpensAt(int index) =>
        OpensAfter(Before(index)) || Before(index) is { } previous && WritesWithoutSpaces(previous);

    private bool ReopensAt(int index, QuotationPair pair)
    {
        if (Before(index) is not { } previous || LastWritten() == pair.Open) return false;
        if (!char.IsWhiteSpace(previous)) return char.GetUnicodeCategory(previous) is UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation;
        return !marks.Spaced || IsWord(After(index));
    }

    private void Single(int index)
    {
        var (before, after) = (Before(index), After(index));
        if (IsWord(before) && IsWord(after))
        {
            _written.Append(InsideLink(index) ? StraightSingle : marks.Apostrophe);
            return;
        }

        if (OpensAfter(before))
        {
            if (after is null || char.IsWhiteSpace(after.Value)) _written.Append(StraightSingle);
            else if (IsElision(index)) _written.Append(marks.Apostrophe);
            else
            {
                _written.Append(marks.Single.Open);
                _open.Add(new OpenQuotation(marks.Single, true));
            }
            return;
        }

        if (Innermost(true) is >= 0 and var open)
        {
            _written.Append(_open[open].Pair.Close);
            _open.RemoveRange(open, _open.Count - open);
            return;
        }

        _written.Append(before is { } previous && char.IsLetter(previous) && !InsideLink(index) ? marks.Apostrophe : StraightSingle);
    }

    private void Existing(int index)
    {
        var mark = text[index];
        _written.Append(mark);
        if (_open.Count > 0 && _open.FindLastIndex(quotation => quotation.Pair.Close == mark) is >= 0 and var closed && !(IsWord(Before(index)) && IsWord(After(index))))
        {
            _open.RemoveRange(closed, _open.Count - closed);
            return;
        }
        if (OpensAfter(Before(index)) && ClosingOf(mark) is { } closing)
            _open.Add(new OpenQuotation(new QuotationPair(mark, closing), SingleMarks.Contains(mark)));
    }

    private char? ClosingOf(char mark) =>
        mark == marks.Double.Open ? marks.Double.Close
        : mark == marks.Single.Open ? marks.Single.Close
        : UsualClosings.TryGetValue(mark, out var closing) ? closing : null;

    private int Innermost(bool single) => _open.FindLastIndex(quotation => quotation.Single == single);

    private bool AfterSpacedOpening() =>
        _written.Length > 1 && _written[^1] == NarrowSpace && _written[^2] == marks.Double.Open;

    private void SpaceBeforeClosing()
    {
        if (_written.Length > 0 && _written[^1] == ' ') _written.Length--;
        if (_written.Length == 0 || !char.IsWhiteSpace(_written[^1])) _written.Append(NarrowSpace);
    }

    private char? LastWritten()
    {
        var last = _written.Length - 1;
        if (last > 0 && _written[last] == NarrowSpace) last--;
        return last >= 0 ? _written[last] : null;
    }

    private bool IsElision(int index)
    {
        var end = index + 1;
        while (end < text.Length && char.IsLetterOrDigit(text[end])) end++;
        var word = text.AsSpan(index + 1, end - index - 1);
        if (word.Length is 2 or 3 && char.IsAsciiDigit(word[0]) && char.IsAsciiDigit(word[1]) && (word.Length == 2 || word[2] == 's')) return true;
        return marks.ElidedWords.Contains(word.ToString()) && !(end < text.Length && text[end] == StraightSingle);
    }

    private bool InsideLink(int index) => links.Any(area => index > area.Start && index < area.End - 1);

    private char? Before(int index) => index > 0 ? text[index - 1] : null;

    private char? After(int index) => index + 1 < text.Length ? text[index + 1] : null;

    private static bool IsWord(char? character) =>
        character is { } value && (char.IsLetterOrDigit(value) || char.GetUnicodeCategory(value) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark);

    private static bool WritesWithoutSpaces(char character) =>
        character is >= '\u0E00' and <= '\u0EFF' or >= '\u1000' and <= '\u109F' or >= '\u1780' and <= '\u17FF' or >= '\u3001' and <= '\u30FF' or >= '\u3400' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF01' and <= '\uFFEF';

    private static bool OpensAfter(char? previous) =>
        previous is not { } value
        || char.IsWhiteSpace(value)
        || char.GetUnicodeCategory(value) is UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.DashPunctuation
        || value is '"' or '/';
}
