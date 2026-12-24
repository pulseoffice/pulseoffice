using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Revisions;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round408CompareWordAnchorTests
{
    [Fact]
    public void A_word_kept_across_a_one_word_replacement_stays_unchanged_instead_of_a_space()
    {
        var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        var editor = services.GetRequiredService<IDocumentEditor>();
        var factory = services.GetRequiredService<ITextDocumentFactory>();
        var history = new UndoStack();
        TextDocument Written(string text)
        {
            var document = factory.Create();
            editor.InsertText(document, history, new DocumentPosition(((ParagraphBlock)document.Body[0]).Id, 0), text);
            return document;
        }
        var original = Written("Alpha base INSERTED mid end.");
        var current = Written("Alpha base mid DELETED end.");

        services.GetRequiredService<IDocumentComparison>().Compare(current, original, history, new RevisionSignature("Ada", DateTimeOffset.UnixEpoch));

        var deletion = Assert.Single(current.Changes.All.OfType<Deletion>());
        Assert.Equal("INSERTED ", string.Concat(deletion.Removed.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text)));
        Assert.Single(current.Changes.All.OfType<Insertion>());
        Assert.Contains("mid", ((ParagraphBlock)current.Body[0]).Text);
    }
}
