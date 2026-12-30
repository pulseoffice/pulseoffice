using System.Text.RegularExpressions;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Text.Spelling;

public sealed record GrammarIssue(WordSpan Span, string Rule, IReadOnlyList<string> Suggestions);

public interface IGrammarRule
{
    IEnumerable<GrammarIssue> Find(string text, LanguageTag language);
}

public interface IGrammarChecker
{
    IReadOnlyList<GrammarIssue> Check(string text, LanguageTag language);
}

public sealed class GrammarChecker(IEnumerable<IGrammarRule> rules) : IGrammarChecker
{
    public IReadOnlyList<GrammarIssue> Check(string text, LanguageTag language)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        return [.. rules.SelectMany(rule => rule.Find(text, language)).OrderBy(issue => issue.Span.Start)];
    }
}

public sealed partial class RepeatedWordRule : IGrammarRule
{
    public IEnumerable<GrammarIssue> Find(string text, LanguageTag language)
    {
        var letters = _cultures.Of(language.Canonical).TextInfo;
        var reported = 0;
        foreach (Match match in Neighbours().Matches(text))
        {
            var word = match.Groups["word"].Value;
            var next = match.Groups["next"];
            if (match.Index < reported || word.Length != next.Length || word.All(char.IsDigit)) continue;
            if (word != next.Value && letters.ToUpper(word) != letters.ToUpper(next.Value)) continue;
            reported = next.Index + next.Length;
            yield return new GrammarIssue(new WordSpan(match.Index, reported - match.Index, text[match.Index..reported]), "repeatedWord", [word]);
        }
    }

    private readonly LanguageCultures _cultures = new();

    [GeneratedRegex(@"\b(?<word>\w+)\s+(?=(?<next>\w+)\b)", RegexOptions.CultureInvariant)]
    private partial Regex Neighbours();
}

public sealed partial class DoubleSpaceRule : IGrammarRule
{
    public IEnumerable<GrammarIssue> Find(string text, LanguageTag language)
    {
        foreach (Match match in Spaces().Matches(text))
        {
            if (match.Index == 0 || match.Index + match.Length >= text.Length) continue;
            yield return new GrammarIssue(new WordSpan(match.Index, match.Length, match.Value), "doubleSpace", [" "]);
        }
    }

    [GeneratedRegex(@"(?<=\S) {2,}(?=\S)", RegexOptions.CultureInvariant)]
    private partial Regex Spaces();
}

public sealed partial class SpaceBeforePunctuationRule : IGrammarRule
{
    public IEnumerable<GrammarIssue> Find(string text, LanguageTag language)
    {
        var french = language.Language == "fr";
        foreach (Match match in Before().Matches(text))
        {
            var mark = match.Groups["mark"].Value;
            if (french && mark is ";" or ":" or "!" or "?") continue;
            yield return new GrammarIssue(new WordSpan(match.Index, match.Length, match.Value), "spaceBeforePunctuation", [mark]);
        }
    }

    [GeneratedRegex(@"(?<=\w) +(?<mark>[,.;:!?])(?![.\w])", RegexOptions.CultureInvariant)]
    private partial Regex Before();
}

public sealed partial class SentenceStartRule(IDocumentCapitals capitals) : IGrammarRule
{
    public SentenceStartRule() : this(new DocumentCapitals())
    {
    }

    public IEnumerable<GrammarIssue> Find(string text, LanguageTag language)
    {
        foreach (Match match in Start().Matches(text))
        {
            var word = match.Groups["word"];
            if (!char.IsLower(word.Value[0]) || capitals.HasOneCase(word.Value[0]) || word.Value.Length < 2 || Abbreviation(text, match.Index)
                || match.Index > 0 && OrdinalNumbers.EndsAt(text[match.Index - 1], text[match.Index], language.Language)) continue;
            var fixedWord = capitals.Initial(word.Value, _cultures.Of(language.Canonical));
            yield return new GrammarIssue(new WordSpan(word.Index, word.Length, word.Value), "sentenceCapital", [fixedWord]);
        }
    }

    private readonly LanguageCultures _cultures = new();
    private bool Abbreviation(string text, int dot)
    {
        var start = dot;
        while (start > 0 && char.IsLetter(text[start - 1])) start--;
        return dot - start is > 0 and <= 3 && dot >= 1 && text[dot] == '.' && char.IsLower(text[start]);
    }

    [GeneratedRegex(@"[.!?]\s+(?<word>\p{L}+)", RegexOptions.CultureInvariant)]
    private partial Regex Start();
}
