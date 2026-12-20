using PulseOffice.Localization;
using PulseOffice.Text.Spelling;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Spelling;

public sealed record SpellingSpot(string Text, int Offset, string? Language, string Scope, Action<WordSpan, string> Replace);

public sealed record SpellingWord(string Text, WordSpan Word, string? Language, string Scope);

public interface ISpellingMenu
{
    IReadOnlyList<ContextMenuChoice> Choices(SpellingSpot spot);

    IReadOnlyList<ContextMenuChoice> Choices(SpellingWord word, IReadOnlyList<string> suggestions, Action<string> replace);

    IReadOnlyList<ContextMenuChoice> Choices(Avalonia.Controls.TextBox box, string? language, Func<int, string> scope);

    IReadOnlyList<ContextMenuChoice> Choices(Avalonia.Controls.TextBox box, Avalonia.Point pointer, string? language, Func<int, string> scope);
}

public sealed class SpellingMenu(
    ISpellChecker checker, ITextLanguageResolver languages, IUserDictionary words, ISpellingIgnores ignores,
    ITextCatalog texts, IAutoCorrectEntries? autoCorrect = null) : ISpellingMenu
{
    public const int MaximumCorrections = 6;

    public const int MaximumAutoCorrections = 3;

    public IReadOnlyList<ContextMenuChoice> Choices(SpellingSpot spot)
    {
        ArgumentNullException.ThrowIfNull(spot);
        if (string.IsNullOrWhiteSpace(spot.Text)) return [];
        var tag = languages.Resolve(spot.Language);
        if (!checker.HasDictionary(tag)) return [];
        var mistake = checker.Check(spot.Text, tag, MaximumCorrections)
            .FirstOrDefault(candidate => candidate.Word.Start <= spot.Offset && spot.Offset <= candidate.Word.End
                                         && !ignores.Ignores(spot.Text, candidate.Word, spot.Scope));
        if (mistake is null) return [];
        return Choices(new SpellingWord(spot.Text, mistake.Word, spot.Language, spot.Scope), mistake.Suggestions,
            replacement => spot.Replace(mistake.Word, replacement));
    }

    public IReadOnlyList<ContextMenuChoice> Choices(Avalonia.Controls.TextBox box, Avalonia.Point pointer, string? language, Func<int, string> scope)
    {
        ArgumentNullException.ThrowIfNull(box);
        PlaceCaret(box, pointer);
        return Choices(box, language, scope);
    }

    private static void PlaceCaret(Avalonia.Controls.TextBox box, Avalonia.Point pointer)
    {
        if (box.SelectionStart != box.SelectionEnd) return;
        if (Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(box).OfType<Avalonia.Controls.Presenters.TextPresenter>().FirstOrDefault() is not { } presenter) return;
        if (Avalonia.VisualExtensions.TranslatePoint(box, pointer, presenter) is not { } local) return;
        var hit = presenter.TextLayout.HitTestPoint(local);
        var index = Math.Clamp(hit.TextPosition + (hit.IsTrailing ? 1 : 0), 0, box.Text?.Length ?? 0);
        box.SelectionStart = index;
        box.SelectionEnd = index;
        box.CaretIndex = index;
    }

    public IReadOnlyList<ContextMenuChoice> Choices(Avalonia.Controls.TextBox box, string? language, Func<int, string> scope)
    {
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(scope);
        if (box.IsReadOnly || box.Text is not { Length: > 0 } text) return [];
        var caret = Math.Clamp(box.CaretIndex, 0, text.Length);
        var start = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        var end = text.IndexOf('\n', caret) is var found and >= 0 ? found : text.Length;
        var paragraph = text[start..end].TrimEnd('\r');
        var index = text[..start].Count(character => character == '\n');
        return Choices(new SpellingSpot(paragraph, caret - start, language, scope(index), (word, replacement) =>
        {
            box.SelectionStart = start + word.Start;
            box.SelectionEnd = start + word.End;
            box.SelectedText = replacement;
        }));
    }

    public IReadOnlyList<ContextMenuChoice> Choices(SpellingWord word, IReadOnlyList<string> suggestions, Action<string> replace)
    {
        ArgumentNullException.ThrowIfNull(word);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(replace);
        var offered = suggestions.Take(MaximumCorrections).ToList();
        var text = word.Word.Text;
        var choices = offered.Select(suggestion => new ContextMenuChoice(suggestion, () => replace(suggestion))).ToList();
        choices.Add(new ContextMenuChoice(texts["spelling.prompt.ignore"], () => ignores.IgnoreOnce(word.Scope, word.Text, word.Word)));
        choices.Add(new ContextMenuChoice(texts["spelling.prompt.ignoreall"], () => ignores.IgnoreEverywhere(text)));
        choices.Add(new ContextMenuChoice(texts["spelling.prompt.learn"], () => words.Add(text)));
        if (autoCorrect is null) return choices;
        choices.AddRange(offered.Take(MaximumAutoCorrections).Select(suggestion => new ContextMenuChoice(texts.Format("spelling.menu.autoCorrect", suggestion), () =>
        {
            autoCorrect.Add(word.Language, text, suggestion);
            replace(suggestion);
        })));
        return choices;
    }
}
