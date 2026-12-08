using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Revisions;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class TypingInsideForeignInsertionTests
{
    private static readonly DateTimeOffset Day = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
    private readonly ITrackedEditing _tracked;
    private readonly IChangeRegions _regions;
    private readonly IRevisionResolver _resolver;
    private readonly TextDocument _document;
    private readonly UndoStack _history = new();
    private readonly string _id;

    public TypingInsideForeignInsertionTests()
    {
        var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        _tracked = services.GetRequiredService<ITrackedEditing>();
        _regions = services.GetRequiredService<IChangeRegions>();
        _resolver = services.GetRequiredService<IRevisionResolver>();
        _document = services.GetRequiredService<ITextDocumentFactory>().Create();
        _id = ((ParagraphBlock)_document.Body[0]).Id;
        services.GetRequiredService<IDocumentEditor>().InsertText(_document, _history, new DocumentPosition(_id, 0), "hello");
        _tracked.InsertText(_document, _history, new DocumentPosition(_id, 5), "abc", new RevisionSignature("Bruno", Day));
    }

    private string AuthorAt(int offset) =>
        _regions.Map(_document).Regions.Single(region => region.Change is Insertion
            && region.Start.Offset <= offset && region.End.Offset > offset).Change.Author;

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    public void Text_typed_in_or_beside_another_authors_insertion_is_credited_to_the_typist(int offset)
    {
        _tracked.InsertText(_document, _history, new DocumentPosition(_id, offset), "X", new RevisionSignature("Ada", Day));

        Assert.Equal("Ada", AuthorAt(offset));
        Assert.All(Enumerable.Range(5, 4).Where(at => at != offset), at => Assert.Equal("Bruno", AuthorAt(at)));
    }

    [Fact]
    public void Typing_after_reject_all_and_undo_is_credited_to_the_typist()
    {
        _resolver.ResolveAll(_document, _history, RevisionVerdict.Reject);
        _history.Undo();

        _tracked.InsertText(_document, _history, new DocumentPosition(_id, 6), " N", new RevisionSignature("Ada", Day));

        Assert.Equal("Ada", AuthorAt(6));
        Assert.Equal("Ada", AuthorAt(7));
        Assert.Equal("Bruno", AuthorAt(5));
        Assert.Equal("Bruno", AuthorAt(8));
    }
}
