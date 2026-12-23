using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round395ProofingFieldTests
{
    private sealed class EveryWordWrong : ISpellChecker
    {
        public bool HasDictionary(LanguageTag language) => true;

        public IReadOnlyList<SpellingMistake> Check(string text, LanguageTag language, int suggestions = 6) =>
            [.. System.Text.RegularExpressions.Regex.Matches(text, @"\w+").Select(match => new SpellingMistake(new WordSpan(match.Index, match.Length, match.Value), []))];

        public bool IsCorrect(string word, LanguageTag language) => false;
    }

    [Fact]
    public Task Field_results_are_not_spell_checked() => FolioScene.Session.Dispatch(() =>
    {
        TextRun[] runs = [new TextRun("errore "), new TextRun("«NEXT»") { Field = TextFieldKind.Database, FieldArgument = "NEXT" }];
        var block = new ParagraphBlock("p", new TextParagraph(string.Empty).WithRuns(runs));
        var scene = new FolioScene(document => document.Body.Replace([block]));
        var services = scene.Services;
        var proofing = new FolioProofing(new EveryWordWrong(), services.GetRequiredService<IGrammarChecker>(), services.GetRequiredService<ITextLanguageResolver>(),
            services.GetRequiredService<IAutoSpellSettings>(), new NoWords(), services.GetRequiredService<PulseOffice.Text.Spelling.Dictionaries.IDictionaryChanges>(),
            services.GetRequiredService<IFolioLanguages>(), services.GetRequiredService<IStoryCatalog>());

        var marks = proofing.Marks(scene.Document, "p", block.Content, always: true).Where(mark => !mark.Grammar);

        Assert.Equal([(0, 6)], marks.Select(mark => (mark.Start, mark.Length)));
    }, CancellationToken.None);
}
