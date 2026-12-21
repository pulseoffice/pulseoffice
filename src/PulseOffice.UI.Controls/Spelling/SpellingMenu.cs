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
        if (IndexAt(box, pointer) is not { } index) return Choices(box, language, scope);
        LeaveSelectionElsewhere(box, index);
        return ChoicesAt(box, index, language, scope);
    }

    private static void LeaveSelectionElsewhere(Avalonia.Controls.TextBox box, int index)
    {
        if (index >= Math.Min(box.SelectionStart, box.SelectionEnd) && index <= Math.Max(box.SelectionStart, box.SelectionEnd) && box.SelectionStart != box.SelectionEnd) return;
        box.SelectionStart = index;
        box.SelectionEnd = index;
        box.CaretIndex = index;
    }

    private static int? IndexAt(Avalonia.Controls.TextBox box, Avalonia.Point pointer)
    {
        if (box.Parent is Text.Editing.InlineTextEditor { Frame: not null } inline)
            return Avalonia.VisualExtensions.TranslatePoint(box, pointer, inline) is { } at ? inline.IndexAt(at) : null;
        if (Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(box).OfType<Avalonia.Controls.Presenters.TextPresenter>().FirstOrDefault() is not { } presenter) return null;
        if (Avalonia.VisualExtensions.TranslatePoint(box, pointer, presenter) is not { } local) return null;
        var hit = presenter.TextLayout.HitTestPoint(local);
        return Math.Clamp(hit.TextPosition + (hit.IsTrailing ? 1 : 0), 0, box.Text?.Length ?? 0);
    }

    public IReadOnlyList<ContextMenuChoice> Choices(Avalonia.Controls.TextBox box, string? language, Func<int, string> scope)
    {
        ArgumentNullException.ThrowIfNull(box);
        return ChoicesAt(box, box.CaretIndex, language, scope);
    }

    private IReadOnlyList<ContextMenuChoice> ChoicesAt(Avalonia.Controls.TextBox box, int index, string? language, Func<int, string> scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (box.IsReadOnly || box.Text is not { Length: > 0 } text) return [];
        var caret = Math.Clamp(index, 0, text.Length);
        var start = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        var end = text.IndexOf('\n', caret) is var found and >= 0 ? found : text.Length;
        var paragraph = text[start..end].TrimEnd('\r');
        var line = text[..start].Count(character => character == '\n');
        return Choices(new SpellingSpot(paragraph, caret - start, language, scope(line), (word, replacement) =>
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
