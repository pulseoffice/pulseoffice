using System.Globalization;
using System.Text.RegularExpressions;
using PulseOffice.Documents.Blocks;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Documents.Editing;

public interface IDocumentSearch
{
    IReadOnlyList<DocumentRange> FindAll(IEnumerable<ParagraphBlock> paragraphs, SearchQuery query);

    IReadOnlyList<SearchMatch> Matches(IEnumerable<SearchStory> stories, SearchQuery query);

    SearchMatch? Next(IReadOnlyList<SearchMatch> matches, IReadOnlyList<SearchStory> stories, DocumentPosition from, bool backwards = false);

    string Replacement(SearchMatch match, SearchQuery query, string replacement);

    string Replacement(ParagraphBlock paragraph, DocumentRange found, SearchQuery query, string replacement);

    bool IsValid(SearchQuery query);
}

public sealed class DocumentSearch(ISearchTextBuilder builder, IWordWildcards wildcards, PulseOffice.Documents.Styles.IStyleResolver styles, IStraightQuotes quotes) : IDocumentSearch
{
    public DocumentSearch(ISearchTextBuilder builder, IWordWildcards wildcards, PulseOffice.Documents.Styles.IStyleResolver styles) : this(builder, wildcards, styles, new StraightQuotes())
    {
    }

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

    private const string AnyCharacter = "[^\\n\\f\\u000E\\u001D]";

    public DocumentSearch() : this(new SearchTextBuilder(), new WordWildcards(), new PulseOffice.Documents.Styles.StyleResolver(), new StraightQuotes())
    {
    }

    private readonly IReadOnlyDictionary<char, string> _literals = new Dictionary<char, string>
    {
        ['t'] = "\t",
        ['l'] = "\u2028",
        ['s'] = " ",
        ['~'] = "‑",
        ['-'] = "­",
        ['^'] = "\\^",
        ['p'] = "\\n",
        ['m'] = "\\f",
        ['n'] = "\\u000E",
        ['b'] = "\\u001D",
        ['?'] = AnyCharacter,
        ['#'] = "[0-9]",
        ['$'] = "\\p{L}",
        ['w'] = "[ \\t\\u00A0]+",
    };

    private readonly IReadOnlyDictionary<char, string> _replacements = new Dictionary<char, string>
    {
        ['t'] = "\t",
        ['l'] = "\u2028",
        ['s'] = " ",
        ['~'] = "‑",
        ['-'] = "­",
        ['^'] = "^",
        ['p'] = "\n",
        ['m'] = "\f",
        ['n'] = "\u000E",
        ['b'] = "\u001D",
    };

    public IReadOnlyList<DocumentRange> FindAll(IEnumerable<ParagraphBlock> paragraphs, SearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        return [.. Matches([new SearchStory([.. paragraphs])], query).Select(match => match.Range)];
    }

    public IReadOnlyList<SearchMatch> Matches(IEnumerable<SearchStory> stories, SearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(query);
        if (query.IsEmpty) return [];
        Regex? pattern = null;
        var similar = query.Similar && query.Text.Length > 0 && !query.Regex && !query.Wildcards;
        var literal = !similar && query.Text.Length > 0 && !query.Regex && !query.Wildcards && !NeedsPattern(query.Text);
        if (query.Text.Length > 0 && !literal && !similar && (pattern = Pattern(query)) is null) return [];
        var found = new List<SearchMatch>();
        foreach (var story in stories)
        {
            var text = builder.Build(story);
            var spans = query.Text.Length == 0 ? FormatSpans(text, query.Format!)
                : similar ? Similarly(text.Text, query)
                : literal ? Literally(text.Text, query, Carets(query.Text, "^&"))
                : Patterned(text.Text, pattern!);
            foreach (var (start, end, match) in spans)
            {
                if (end <= start) continue;
                if (query.WholeWords && !query.Wildcards && !(IsWordEdge(text.Text, start - 1) && IsWordEdge(text.Text, end))) continue;
                if (query.HasFormat && !Fits(text, start, end, query.Format!)) continue;
                found.Add(text.Match(start, end, match));
            }
        }
        return query.Within is { } within ? Inside(found, stories, within) : found;
    }

    private static List<SearchMatch> Inside(List<SearchMatch> found, IEnumerable<SearchStory> stories, DocumentRange within)
    {
        var order = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var paragraph in stories.SelectMany(story => story.Paragraphs)) order.TryAdd(paragraph.Id, order.Count);
        long Key(DocumentPosition position) => order.TryGetValue(position.ParagraphId, out var index) ? ((long)index << 32) + position.Offset : -1;
        var (first, last) = (Key(within.Start), Key(within.End));
        if (first > last) (first, last) = (last, first);
        return [.. found.Where(match => match.CommentId is null && Key(match.Range.Start) >= first && Key(match.Range.End) <= last && first >= 0)];
    }

    private IEnumerable<(int Start, int End, Match? Match)> Similarly(string text, SearchQuery query)
    {
        var wanted = Words(query.Text);
        if (wanted.Count == 0) yield break;
        var target = query.Text[wanted[0].Start..wanted[^1].End];
        var limit = Math.Clamp(target.Length / 4, 1, 3);
        var words = Words(text);
        var next = 0;
        for (var i = 0; i + wanted.Count <= words.Count; i++)
        {
            var (start, end) = (words[i].Start, words[i + wanted.Count - 1].End);
            if (start < next || text.AsSpan(start, end - start).IndexOfAny(Breaks) >= 0) continue;
            if (Math.Abs(end - start - target.Length) > limit) continue;
            if (Distance(text.AsSpan(start, end - start), target, query.MatchCase) > limit) continue;
            next = end;
            yield return (start, end, null);
        }
    }

    private List<(int Start, int End)> Words(string text)
    {
        var words = new List<(int, int)>();
        for (var i = 0; i < text.Length;)
        {
            if (IsWordEdge(text, i)) { i++; continue; }
            var start = i;
            while (i < text.Length && !IsWordEdge(text, i)) i++;
            words.Add((start, i));
        }
        return words;
    }

    private static int Distance(ReadOnlySpan<char> found, string wanted, bool matchCase)
    {
        var previous = new int[wanted.Length + 1];
        var current = new int[wanted.Length + 1];
        for (var j = 0; j <= wanted.Length; j++) previous[j] = j;
        for (var i = 1; i <= found.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= wanted.Length; j++)
            {
                var same = matchCase ? found[i - 1] == wanted[j - 1] : char.ToLowerInvariant(found[i - 1]) == char.ToLowerInvariant(wanted[j - 1]);
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (same ? 0 : 1));
            }
            (previous, current) = (current, previous);
        }
        return previous[wanted.Length];
    }

    public SearchMatch? Next(IReadOnlyList<SearchMatch> matches, IReadOnlyList<SearchStory> stories, DocumentPosition from, bool backwards = false)
    {
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(stories);
        if (matches.Count == 0) return null;
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var paragraph in stories.SelectMany(story => story.Paragraphs)) index.TryAdd(paragraph.Id, index.Count);
        var at = index.GetValueOrDefault(from.ParagraphId, -1);
        int Order(DocumentPosition position) => index.GetValueOrDefault(position.ParagraphId, -1);
        if (backwards)
        {
            return matches.LastOrDefault(match => Order(match.Range.Start) < at || Order(match.Range.Start) == at && match.Range.Start.Offset < from.Offset)
                ?? matches[^1];
        }
        return matches.FirstOrDefault(match => Order(match.Range.Start) > at || Order(match.Range.Start) == at && match.Range.Start.Offset >= from.Offset)
            ?? matches[0];
    }

    public bool IsValid(SearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return query.Text.Length == 0 || Pattern(query) is not null;
    }

    public string Replacement(SearchMatch match, SearchQuery query, string replacement)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(replacement);
        if (query.Wildcards && match.Pattern is { } wild) return wild.Result(Carets(wildcards.Replacement(replacement), "$0"));
        if (query.Regex && match.Pattern is { } regex) return regex.Result(Carets(Escapes(replacement), "$0"));
        return Carets(replacement, match.Found);
    }

    public string Replacement(ParagraphBlock paragraph, DocumentRange found, SearchQuery query, string replacement)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        var match = Matches([new SearchStory([paragraph])], query).FirstOrDefault(candidate => candidate.Range == found)
            ?? new SearchMatch(found, paragraph.Text[Math.Clamp(found.Start.Offset, 0, paragraph.Length)..Math.Clamp(found.End.Offset, 0, paragraph.Length)]);
        return Replacement(match, query, replacement);
    }

    private string Escapes(string replacement)
    {
        var built = new System.Text.StringBuilder(replacement.Length);
        for (var i = 0; i < replacement.Length; i++)
        {
            if (replacement[i] == '\\' && i + 1 < replacement.Length && replacement[i + 1] is 't' or 'n' or '\\')
            {
                built.Append(replacement[i + 1] switch { 't' => "\t", 'n' => "\n", _ => "\\" });
                i++;
                continue;
            }
            built.Append(replacement[i]);
        }
        return built.ToString();
    }

    private string Carets(string replacement, string whole)
    {
        var built = new System.Text.StringBuilder(replacement.Length);
        for (var i = 0; i < replacement.Length; i++)
        {
            if (replacement[i] == '^' && i + 1 < replacement.Length)
            {
                var code = replacement[i + 1];
                if (code == '&' || _replacements.ContainsKey(code))
                {
                    built.Append(code == '&' ? whole : _replacements[code]);
                    i++;
                    continue;
                }
            }
            built.Append(replacement[i]);
        }
        return built.ToString();
    }

    private Regex? Pattern(SearchQuery query)
    {
        var source = query.Wildcards ? wildcards.Pattern(query.Text) : query.Regex ? query.Text : Plain(query.Text);
        if (source is null) return null;
        var options = RegexOptions.CultureInvariant
            | (query.Regex && !query.Wildcards ? RegexOptions.Multiline : RegexOptions.None)
            | (query.MatchCase || query.Wildcards ? RegexOptions.None : RegexOptions.IgnoreCase);
        try
        {
            return new Regex(source, options, MatchTimeout);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private string Plain(string text)
    {
        var built = new System.Text.StringBuilder(text.Length * 2);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '^' && i + 1 < text.Length && _literals.TryGetValue(text[i + 1], out var token))
            {
                built.Append(token);
                i++;
                continue;
            }
            built.Append(Regex.Escape(text[i].ToString()));
        }
        return built.ToString();
    }

    private bool NeedsPattern(string text)
    {
        for (var i = 0; i + 1 < text.Length; i++)
        {
            if (text[i] != '^') continue;
            if (text[i + 1] is '?' or '#' or '$' or 'w' or 'p' or 'm' or 'n' or 'b') return true;
            i++;
        }
        return false;
    }

    private IEnumerable<(int Start, int End, Match? Match)> Literally(string text, SearchQuery query, string literal)
    {
        text = quotes.Comparable(text, literal);
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        var options = query.MatchCase ? CompareOptions.Ordinal : CompareOptions.IgnoreCase;
        var from = 0;
        while (from < text.Length)
        {
            var relative = compare.IndexOf(text.AsSpan(from), literal, options, out var length);
            if (relative < 0) yield break;
            var at = from + relative;
            var end = at + length;
            if (length > 0 && text.AsSpan(at, length).IndexOfAny(Breaks) < 0) yield return (at, end, null);
            from = Math.Max(end, at + 1);
        }
    }

    private static readonly System.Buffers.SearchValues<char> Breaks =
        System.Buffers.SearchValues.Create([SearchMarks.Paragraph, SearchMarks.Page, SearchMarks.Column, SearchMarks.Section]);

    private IEnumerable<(int Start, int End, Match? Match)> Patterned(string text, Regex pattern)
    {
        var found = new List<(int, int, Match?)>();
        try
        {
            foreach (Match match in pattern.Matches(text))
            {
                if (match.Length > 0) found.Add((match.Index, match.Index + match.Length, match));
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }
        return found;
    }

    private IEnumerable<(int Start, int End, Match? Match)> FormatSpans(SearchText text, SearchFormat format)
    {
        var start = -1;
        for (var i = 0; i <= text.Text.Length; i++)
        {
            var fits = i < text.Text.Length && !text.IsMark(i) && Fits(text, i, i + 1, format);
            if (fits && start < 0) start = i;
            if (fits || start < 0) continue;
            yield return (start, i, null);
            start = -1;
        }
    }

    private bool Fits(SearchText text, int start, int end, SearchFormat format)
    {
        for (var i = start; i < end; i++)
        {
            if (text.ParagraphAt(i) is not { } paragraph) continue;
            if (format.ParagraphStyle is { } style && !string.Equals(paragraph.StyleName, style, StringComparison.Ordinal)) return false;
            var run = text.RunAt(i);
            if (format.CharacterStyle is { } character && !string.Equals(run?.StyleName, character, StringComparison.Ordinal)) return false;
            if (!format.HasCharacterFormat) continue;
            var effective = Effective(text, paragraph, run);
            if (format.Bold is { } bold && effective.Bold != bold) return false;
            if (format.Italic is { } italic && effective.Italic != italic) return false;
            if (format.Underline is { } underline && effective.Underline != underline) return false;
        }
        return true;
    }

    private (bool Bold, bool Italic, bool Underline) Effective(SearchText text, ParagraphBlock paragraph, PulseOffice.Text.Rich.TextRun? run)
    {
        if (text.Styles is not { } sheet)
            return (run?.Bold ?? paragraph.Content.Bold, run?.Italic ?? paragraph.Content.Italic, run?.Underline ?? paragraph.Content.Underline);
        if (run is null)
        {
            var whole = styles.EffectiveParagraph(sheet, paragraph.Content);
            return (whole.Bold, whole.Italic, whole.Underline);
        }
        var resolved = styles.EffectiveRun(sheet, paragraph.Content, run);
        return (resolved.Bold, resolved.Italic, resolved.Underline);
    }

    private bool IsWordEdge(string text, int index) =>
        index < 0 || index >= text.Length || !char.IsLetterOrDigit(text[index]) && text[index] != '_';
}

public sealed record DocumentStatistics(int Words, int Characters, int CharactersWithoutSpaces, int Paragraphs);

public interface IDocumentStatisticsCounter
{
    DocumentStatistics Count(IEnumerable<string> paragraphs);
}

public sealed class DocumentStatisticsCounter : IDocumentStatisticsCounter
{
    public DocumentStatistics Count(IEnumerable<string> paragraphs)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        int words = 0, characters = 0, visible = 0, count = 0;
        foreach (var paragraph in paragraphs)
        {
            if (paragraph.Length > 0) count++;
            var inWord = false;
            var elements = StringInfo.GetTextElementEnumerator(paragraph);
            while (elements.MoveNext())
            {
                var element = (string)elements.Current;
                characters++;
                var space = element.Length == 1 && (char.IsWhiteSpace(element[0]) || element[0] == '\u2028');
                if (!space) visible++;
                if (space) inWord = false;
                else if (!inWord)
                {
                    inWord = true;
                    words++;
                }
            }
        }
        return new DocumentStatistics(words, characters, visible, count);
    }
}
