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

    private static FolioContextMenus Menus(FolioScene scene, PulseOffice.UI.Controls.Services.IAutoCorrectEntries? autoCorrect = null) =>
        new(null!, scene.Services.GetRequiredService<ITableEditing>(), null!, scene.Services.GetRequiredService<IFolioProofing>(),
            new PulseOffice.UI.Controls.Spelling.SpellingMenu(scene.Services.GetRequiredService<ISpellChecker>(), scene.Services.GetRequiredService<ITextLanguageResolver>(),
                scene.Services.GetRequiredService<IUserDictionary>(), scene.Services.GetRequiredService<ISpellingIgnores>(),
                new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), autoCorrect));

    [Fact]
    public Task The_context_menu_offers_the_suggestions_of_the_word_under_the_caret() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(configure: services => services.AddSingleton<ISpellChecker, OneMistake>().AddSingleton<IUserDictionary, Learned>());
        scene.Type("un sbaglio");
        var words = scene.Services.GetRequiredService<IUserDictionary>();
        var menus = Menus(scene);

        var corrections = menus.Corrections(scene.Editor);

        Assert.Equal(["sbaglia", "sbagli", "Ignore once", "Ignore all", "Add to dictionary"], corrections.Select(choice => choice.Title));
        corrections[0].Run();
        Assert.Equal("un sbaglia", scene.Paragraphs[0]);
        Assert.True(scene.Services.GetRequiredService<IAutoSpellSettings>().Enabled);
        corrections[4].Run();
        Assert.True(words.Knows("sbaglio"));
    }, CancellationToken.None);

    private sealed class RecordedAutoCorrect : PulseOffice.UI.Controls.Services.IAutoCorrectEntries
    {
        public List<(string Typed, string Replacement)> Added { get; } = [];

        public void Add(string? language, string typed, string replacement) => Added.Add((typed, replacement));
    }

    [Fact]
    public Task The_context_menu_ignores_once_ignores_all_and_adds_autocorrect_entries() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(configure: services => services.AddSingleton<ISpellChecker, OneMistake>().AddSingleton<IUserDictionary, Learned>());
        scene.Type("un sbaglio");
        var ignores = scene.Services.GetRequiredService<ISpellingIgnores>();
        var menus = Menus(scene, new RecordedAutoCorrect());

        var corrections = menus.Corrections(scene.Editor);

        Assert.Equal(["sbaglia", "sbagli", "Ignore once", "Ignore all", "Add to dictionary", "AutoCorrect to “sbaglia”", "AutoCorrect to “sbagli”"],
            corrections.Select(choice => choice.Title));
        corrections[2].Run();
        Assert.Empty(menus.Corrections(scene.Editor));
        var word = new WordSpan(3, 7, "sbaglio");
        Assert.False(ignores.Ignores("un sbaglio", word, "altro"));
        ignores.IgnoreEverywhere("sbaglio");
        Assert.True(ignores.Ignores("un sbaglio", word, "altro"));
    }, CancellationToken.None);

    [Fact]
    public Task Autocorrect_from_the_context_menu_records_the_entry_and_replaces_the_word() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(configure: services => services.AddSingleton<ISpellChecker, OneMistake>().AddSingleton<IUserDictionary, Learned>());
        scene.Type("un sbaglio");
        var autoCorrect = new RecordedAutoCorrect();
        var menus = Menus(scene, autoCorrect);

        menus.Corrections(scene.Editor)[^1].Run();

        Assert.Equal([("sbaglio", "sbagli")], autoCorrect.Added);
        Assert.Equal("un sbagli", scene.Paragraphs[0]);
    }, CancellationToken.None);
}
