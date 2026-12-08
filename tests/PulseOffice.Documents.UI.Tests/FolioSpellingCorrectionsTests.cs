using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioSpellingCorrectionsTests
{
    private sealed class OneMistake : ISpellChecker
    {
        public bool HasDictionary(LanguageTag language) => true;

        public IReadOnlyList<SpellingMistake> Check(string text, LanguageTag language, int suggestions = 6)
        {
            var at = text.IndexOf("sbaglio", StringComparison.Ordinal);
            return at < 0 ? [] : [new SpellingMistake(new WordSpan(at, 7, "sbaglio"), suggestions > 0 ? ["sbaglia", "sbagli"] : [])];
        }

        public bool IsCorrect(string word, LanguageTag language) => word != "sbaglio";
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

    [Fact]
    public Task The_context_menu_offers_the_suggestions_of_the_word_under_the_caret() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(configure: services => services.AddSingleton<ISpellChecker, OneMistake>().AddSingleton<IUserDictionary, Learned>());
        scene.Type("un sbaglio");
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var words = scene.Services.GetRequiredService<IUserDictionary>();
        var menus = new FolioContextMenus(null!, scene.Services.GetRequiredService<ITableEditing>(), null!, scene.Services.GetRequiredService<IFolioProofing>(), words, texts);

        var corrections = menus.Corrections(scene.Editor);

        Assert.Equal(["sbaglia", "sbagli", "Add to dictionary"], corrections.Select(choice => choice.Title));
        corrections[0].Run();
        Assert.Equal("un sbaglia", scene.Paragraphs[0]);
        Assert.True(scene.Services.GetRequiredService<IAutoSpellSettings>().Enabled);
        corrections[2].Run();
        Assert.True(words.Knows("sbaglio"));
    }, CancellationToken.None);
}
