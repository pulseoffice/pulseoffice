using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Revisions;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class CompareWithPendingChangesTests
{
    [Fact]
    public void Compare_refuses_a_document_with_pending_changes_and_leaves_it_unchanged()
    {
        var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        var editor = services.GetRequiredService<IDocumentEditor>();
        var tracked = services.GetRequiredService<ITrackedEditing>();
        var comparison = services.GetRequiredService<IDocumentComparison>();
        var document = services.GetRequiredService<ITextDocumentFactory>().Create();
        var history = new UndoStack();
        var signature = new RevisionSignature("Ada", new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        var id = ((ParagraphBlock)document.Body[0]).Id;
        editor.InsertText(document, history, new DocumentPosition(id, 0), "the old");
        var original = document.Clone();
        tracked.InsertText(document, history, new DocumentPosition(id, 4), "canvas ", signature);
        var text = ((ParagraphBlock)document.Body[0]).Text;
        var changes = document.Changes.All.Count;

        Assert.Throws<InvalidOperationException>(() => comparison.Compare(document, original, history, signature));

        Assert.Equal(text, ((ParagraphBlock)document.Body[0]).Text);
        Assert.Equal(changes, document.Changes.All.Count);
    }
}
