using PulseOffice.Text.Spelling;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public sealed record DeckMistake(Slide Slide, string ElementId, int Paragraph, SpellingMistake Mistake)
{
    public LanguageTag? Language { get; init; }
}

public static class DeckSpellingScopes
{
    public static string Of(string elementId, int paragraph) => "deck:" + elementId + ":" + paragraph;
}

public interface IDeckSpelling
{
    IReadOnlyList<WordSpan> Misspelled(TextParagraph paragraph, LanguageTag fallback, string? scope = null);

    IReadOnlyList<LanguageTag> Unloaded(TextParagraph paragraph, LanguageTag fallback);

    void Load(LanguageTag language);

    RichText WithLanguage(RichText text, int paragraph, WordSpan word, string language);

    event EventHandler? Changed;

    IEnumerable<DeckMistake> Walk(Presentation deck, int fromSlide, LanguageTag language);

    RichText Replace(RichText text, int paragraph, WordSpan word, string replacement);

    LanguageTag LanguageOf(Presentation deck);
}

public sealed class DeckSpelling(ISpellChecker checker, ITextLanguageResolver languages, ISpellingIgnores ignores) : IDeckSpelling
{
    public event EventHandler? Changed
    {
        add => ignores.Changed += value;
        remove => ignores.Changed -= value;
    }

    public LanguageTag LanguageOf(Presentation deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return languages.Resolve(deck.TextLanguage);
    }

    public IReadOnlyList<WordSpan> Misspelled(TextParagraph paragraph, LanguageTag fallback, string? scope = null) =>
        [.. Mistakes(paragraph, fallback, scope, 0).Select(found => found.Mistake.Word)];

    public IReadOnlyList<LanguageTag> Unloaded(TextParagraph paragraph, LanguageTag fallback)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        return [.. paragraph.EffectiveRuns()
            .Select(run => run.Language is { Length: > 0 } tag ? languages.Resolve(tag) : fallback)
            .Append(fallback)
            .Distinct()
            .Where(language => !checker.IsReady(language))];
    }

    public void Load(LanguageTag language) => checker.HasDictionary(language);

    private IEnumerable<(SpellingMistake Mistake, LanguageTag Language)> Mistakes(TextParagraph paragraph, LanguageTag fallback, string? scope, int suggestions)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        var text = paragraph.Text;
        var position = 0;
        var segments = new List<(int Start, int End, string? Language)>();
        foreach (var run in paragraph.EffectiveRuns())
        {
            var end = position + run.Text.Length;
            if (segments.Count > 0 && segments[^1].Language == run.Language) segments[^1] = segments[^1] with { End = end };
            else segments.Add((position, end, run.Language));
            position = end;
        }
        foreach (var (start, end, tag) in segments)
        {
            if (end <= start || end > text.Length) continue;
            var language = tag is { Length: > 0 } ? languages.Resolve(tag) : fallback;
            foreach (var mistake in checker.Check(text[start..end], language, suggestions))
            {
                var word = mistake.Word with { Start = mistake.Word.Start + start };
                if (!ignores.Ignores(text, word, scope)) yield return (mistake with { Word = word }, language);
            }
        }
    }

    public RichText WithLanguage(RichText text, int paragraph, WordSpan word, string language)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (paragraph < 0 || paragraph >= text.Paragraphs.Count) return text;
        var runs = new List<TextRun>();
        var position = 0;
        foreach (var run in text.Paragraphs[paragraph].EffectiveRuns())
        {
            var from = position;
            position += run.Text.Length;
            var start = Math.Clamp(word.Start - from, 0, run.Text.Length);
            var end = Math.Clamp(word.End - from, 0, run.Text.Length);
            if (end <= start)
            {
                runs.Add(run);
                continue;
            }
            if (start > 0) runs.Add(run with { Text = run.Text[..start] });
            runs.Add(run with { Text = run.Text[start..end], Language = language });
            if (end < run.Text.Length) runs.Add(run with { Text = run.Text[end..] });
        }
        var updated = text.Paragraphs[paragraph].WithRuns(runs);
        return text with { Paragraphs = [.. text.Paragraphs.Select((p, i) => i == paragraph ? updated : p)] };
    }

    public IEnumerable<DeckMistake> Walk(Presentation deck, int fromSlide, LanguageTag language)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var count = deck.Slides.Count;
        if (count == 0) yield break;

        var start = Math.Clamp(fromSlide, 0, count - 1);
        for (var step = 0; step < count; step++)
        {
            var slide = deck.Slides[(start + step) % count];
            foreach (var element in slide.InZOrder().OfType<TextElement>())
            {
                for (var index = 0; index < element.Text.Paragraphs.Count; index++)
                {
                    var paragraph = element.Text.Paragraphs[index];
                    if (paragraph.EffectiveRuns().Any(run => run.Field != TextFieldKind.None)) continue;

                    var scope = DeckSpellingScopes.Of(element.Id, index);
                    foreach (var (mistake, tag) in Mistakes(paragraph, language, scope, 6))
                        yield return new DeckMistake(slide, element.Id, index, mistake) { Language = tag };
                }
            }
        }
    }

    public RichText Replace(RichText text, int paragraph, WordSpan word, string replacement)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (paragraph < 0 || paragraph >= text.Paragraphs.Count) return text;

        var source = text.Paragraphs[paragraph];
        var runs = new List<TextRun>();
        var position = 0;
        var inserted = false;
        var end = word.Start + word.Length;

        foreach (var run in source.EffectiveRuns())
        {
            var from = position;
            var to = position + run.Text.Length;
            position = to;

            if (to <= word.Start || from >= end)
            {
                runs.Add(run);
                continue;
            }

            var before = run.Text[..Math.Max(0, word.Start - from)];
            var after = run.Text[Math.Min(run.Text.Length, end - from)..];
            var middle = inserted ? string.Empty : replacement;
            inserted = true;

            var rewritten = before + middle + after;
            if (rewritten.Length > 0) runs.Add(run with { Text = rewritten });
        }

        var updated = source.WithRuns(runs);
        return text with { Paragraphs = [.. text.Paragraphs.Select((p, i) => i == paragraph ? updated : p)] };
    }
}
