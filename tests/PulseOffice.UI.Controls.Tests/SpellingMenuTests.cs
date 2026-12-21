using PulseOffice.Text.Spelling;
using PulseOffice.UI.Controls.Spelling;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SpellingMenuTests
{
    private sealed class TehChecker : ISpellChecker
    {
        public bool HasDictionary(LanguageTag language) => true;

        public IReadOnlyList<SpellingMistake> Check(string text, LanguageTag language, int suggestions = 6)
        {
            var found = new List<SpellingMistake>();
            for (var at = text.IndexOf("teh", StringComparison.Ordinal); at >= 0; at = text.IndexOf("teh", at + 1, StringComparison.Ordinal))
                found.Add(new SpellingMistake(new WordSpan(at, 3, "teh"), suggestions > 0 ? ["the"] : []));
            return found;
        }

        public bool IsCorrect(string word, LanguageTag language) => word != "teh";
    }

    private sealed class Learned : IUserDictionary
    {
        private readonly HashSet<string> _words = [];

        public IReadOnlyCollection<string> Words => _words;

        public event EventHandler? Changed;

        public bool Knows(string word) => _words.Contains(word);

        public void Add(string word)
        {
            _words.Add(word);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public bool Remove(string word) => _words.Remove(word);
    }

    private readonly SpellingIgnores _ignores = new();
    private readonly Learned _words = new();

    private SpellingMenu Menu() => new(new TehChecker(), new TextLanguageResolver(), _words, _ignores,
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

    [Fact]
    public void The_menu_offers_the_word_at_the_offset_and_replaces_only_it()
    {
        const string Text = "teh cat and teh dog";
        string? replaced = null;
        var choices = Menu().Choices(new SpellingSpot(Text, 13, "en-US", "cell", (word, replacement) => replaced = Text[..word.Start] + replacement + Text[word.End..]));

        Assert.Equal(["the", "Ignore once", "Ignore all", "Add to dictionary"], choices.Select(choice => choice.Title));
        choices[0].Run();
        Assert.Equal("teh cat and the dog", replaced);
    }

    [Fact]
    public void Ignore_once_from_the_menu_leaves_the_other_occurrence_offered()
    {
        const string Text = "teh cat and teh dog";
        var menu = Menu();

        menu.Choices(new SpellingSpot(Text, 0, "en-US", "cell", (_, _) => { }))[1].Run();

        Assert.Empty(menu.Choices(new SpellingSpot(Text, 1, "en-US", "cell", (_, _) => { })));
        Assert.NotEmpty(menu.Choices(new SpellingSpot(Text, 13, "en-US", "cell", (_, _) => { })));
    }

    [Fact]
    public Task Right_clicking_another_misspelled_word_offers_its_corrections_while_a_word_is_selected() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var box = new Avalonia.Controls.TextBox { Text = "fine teh", FontSize = 20, Width = 300 };
        var window = new Avalonia.Controls.Window { Width = 320, Height = 100, Content = box };
        window.Show();
        var presenter = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(box).OfType<Avalonia.Controls.Presenters.TextPresenter>().Single();
        Avalonia.Point At(int index) => Avalonia.VisualExtensions.TranslatePoint(presenter, presenter.TextLayout.HitTestTextPosition(index).Center, box)!.Value;
        box.SelectionStart = 0;
        box.SelectionEnd = 4;

        Assert.Empty(Menu().Choices(box, At(2), "en-US", _ => "cell"));
        Assert.Equal("fine", box.SelectedText);
        Assert.NotEmpty(Menu().Choices(box, At(6), "en-US", _ => "cell"));
        Assert.Equal(string.Empty, box.SelectedText);

        box.SelectAll();
        Assert.NotEmpty(Menu().Choices(box, At(6), "en-US", _ => "cell"));
        Assert.Equal("fine teh", box.SelectedText);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public void No_choices_away_from_a_mistake()
    {
        Assert.Empty(Menu().Choices(new SpellingSpot("teh cat", 6, "en-US", "cell", (_, _) => { })));
    }
}
