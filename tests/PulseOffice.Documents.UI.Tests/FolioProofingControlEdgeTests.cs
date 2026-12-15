using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Controls;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioProofingControlEdgeTests
{
    private sealed class EveryWordWrong : ISpellChecker
    {
        public bool HasDictionary(LanguageTag language) => true;

        public IReadOnlyList<SpellingMistake> Check(string text, LanguageTag language, int suggestions = 6) =>
            [.. System.Text.RegularExpressions.Regex.Matches(text, @"\w+").Select(match => new SpellingMistake(new WordSpan(match.Index, match.Length, match.Value), []))];

        public bool IsCorrect(string word, LanguageTag language) => false;
    }

    [Fact]
    public Task A_content_control_edge_is_a_word_boundary() => FolioScene.Session.Dispatch(() =>
    {
        var block = new ParagraphBlock("p", "misspeledAlfa")
        {
            Marks = [new ContentControlMark(9, "c", MarkEdge.Start) { Control = new ContentControl() }, new ContentControlMark(13, "c", MarkEdge.End)],
        };
        var scene = new FolioScene(document => document.Body.Replace([block]));
        var services = scene.Services;
        var proofing = new FolioProofing(new EveryWordWrong(), services.GetRequiredService<IGrammarChecker>(), services.GetRequiredService<ITextLanguageResolver>(),
            services.GetRequiredService<IAutoSpellSettings>(), new NoWords(), services.GetRequiredService<PulseOffice.Text.Spelling.Dictionaries.IDictionaryChanges>(),
            services.GetRequiredService<IFolioLanguages>(), services.GetRequiredService<IStoryCatalog>());

        var marks = proofing.Marks(scene.Document, "p", block.Content, always: true).Where(mark => !mark.Grammar);

        Assert.Equal([(0, 9), (9, 4)], marks.Select(mark => (mark.Start, mark.Length)));
    }, CancellationToken.None);

    [Fact]
    public Task Placeholder_text_of_a_content_control_is_not_spell_checked() => FolioScene.Session.Dispatch(() =>
    {
        var block = new ParagraphBlock("p", "misspeledAlfa")
        {
            Marks = [new ContentControlMark(9, "c", MarkEdge.Start) { Control = new ContentControl { ShowingPlaceholder = true } }, new ContentControlMark(13, "c", MarkEdge.End)],
        };
        var scene = new FolioScene(document => document.Body.Replace([block]));
        var services = scene.Services;
        var proofing = new FolioProofing(new EveryWordWrong(), services.GetRequiredService<IGrammarChecker>(), services.GetRequiredService<ITextLanguageResolver>(),
            services.GetRequiredService<IAutoSpellSettings>(), new NoWords(), services.GetRequiredService<PulseOffice.Text.Spelling.Dictionaries.IDictionaryChanges>(),
            services.GetRequiredService<IFolioLanguages>(), services.GetRequiredService<IStoryCatalog>());

        var marks = proofing.Marks(scene.Document, "p", block.Content, always: true).Where(mark => !mark.Grammar);

        Assert.Equal([(0, 9)], marks.Select(mark => (mark.Start, mark.Length)));
    }, CancellationToken.None);
}
