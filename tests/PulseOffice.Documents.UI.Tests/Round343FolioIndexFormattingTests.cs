using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round343FolioIndexFormattingTests
{
    private static void WithContents(TextDocument document) => document.Body.Replace(
    [
        new SectionBlock("s1", "Table of Contents1", new BlockContainer([new ParagraphBlock("t1", "Voce", "Contents 1")]))
        {
            Index = new IndexDefinition(IndexKind.Contents),
            Protected = true,
        },
        new ParagraphBlock("p1", "Testo"),
    ]);

    [Fact]
    public Task Formatting_a_selection_that_spans_a_table_of_contents_applies_to_all_of_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(WithContents);
        scene.Editor.SelectAll();

        Assert.True(scene.Editor.Toggle(CharacterToggle.Italic));

        var paragraphs = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Concat(scene.Document.Body.Blocks.OfType<SectionBlock>().SelectMany(section => section.Content.Blocks.OfType<ParagraphBlock>()));
        Assert.All(paragraphs, paragraph => Assert.All(paragraph.Content.Runs, run => Assert.True(run.Italic)));
    }, CancellationToken.None);

    [Fact]
    public Task Typing_inside_a_table_of_contents_is_still_refused() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(WithContents);
        scene.Editor.Select(new DocumentPosition("t1", 1), new DocumentPosition("t1", 1));

        scene.Type("x");

        Assert.Equal("Voce", scene.Document.Body.Blocks.OfType<SectionBlock>().Single().Content.Blocks.OfType<ParagraphBlock>().Single().Text);
    }, CancellationToken.None);
}
