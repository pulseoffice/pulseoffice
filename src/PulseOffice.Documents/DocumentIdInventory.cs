using PulseOffice.Documents.Blocks;

namespace PulseOffice.Documents;

public interface IDocumentIdInventory
{
    IReadOnlyList<string> Ids(TextDocument document);

    void ReserveAll(TextDocument document);
}

public sealed class DocumentIdInventory(IBlockTree tree) : IDocumentIdInventory
{
    public DocumentIdInventory() : this(new BlockTree())
    {
    }

    public IReadOnlyList<string> Ids(TextDocument document)
    {
        var containers = new[] { document.Body }
            .Concat(document.Notes.All.Select(note => note.Content))
            .Concat(document.Comments.All.Select(comment => comment.Content))
            .Concat(document.Objects.All.Select(item => item.Content.Story).OfType<BlockContainer>())
            .Concat(document.Changes.All.OfType<Annotations.Deletion>().Select(deletion => deletion.Removed))
            .Concat(document.Styles.Page.All.SelectMany(page => new[] { page.Header, page.Footer }).SelectMany(part => new[] { part.Default, part.First, part.Even }).OfType<BlockContainer>());
        return [.. containers.SelectMany(tree.Blocks).Select(block => block.Id)
            .Concat(document.Notes.All.Select(note => note.Id)).Concat(document.Comments.All.Select(comment => comment.Id))
            .Concat(document.Objects.All.Select(item => item.Id)).Concat(document.Changes.All.Select(change => change.Id)).Distinct(StringComparer.Ordinal)];
    }

    public void ReserveAll(TextDocument document)
    {
        foreach (var id in Ids(document)) document.Ids.Reserve(id);
    }
}
