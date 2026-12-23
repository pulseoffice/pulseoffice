using System.Globalization;
using DocumentFormat.OpenXml;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxRowChanges
{
    private readonly RecordedMoments _moments = new();

    public string? Read(W.TableRowProperties? properties, DocxReadContext context) =>
        properties is null ? null
        : properties.GetFirstChild<W.Deleted>() is { } deleted ? Read(new TrackChangeKind(deleted, false), context)
        : properties.GetFirstChild<W.Inserted>() is { } inserted ? Read(new TrackChangeKind(inserted, true), context)
        : null;

    public string? Read(W.TableCellProperties? properties, DocxReadContext context) =>
        properties is null ? null
        : properties.GetFirstChild<W.CellDeletion>() is { } deleted ? Read(new TrackChangeKind(deleted, false), context)
        : properties.GetFirstChild<W.CellInsertion>() is { } inserted ? Read(new TrackChangeKind(inserted, true), context)
        : null;

    private string Read(TrackChangeKind kind, DocxReadContext context)
    {
        var author = kind.Element.Author?.Value ?? string.Empty;
        var date = _moments.Read(kind.Element.Date?.InnerText) ?? DateTimeOffset.UnixEpoch;
        var id = context.Document.NextId("change");
        TrackedChange change = kind.Inserted ? new Insertion(id, author, date) : new Deletion(id, author, date, new BlockContainer());
        context.Document.Changes.Add(change);
        return change.Id;
    }

    public OpenXmlElement? Write(TableRow row, DocxWriteContext context) =>
        row.ChangeId is { } id ? Write(id, context.Document.Changes.Find(id) switch
        {
            Insertion => new W.Inserted(),
            Deletion => new W.Deleted(),
            _ => null,
        }, context) : null;

    public OpenXmlElement? Write(TableCell cell, DocxWriteContext context) =>
        cell.ChangeId is { } id ? Write(id, context.Document.Changes.Find(id) switch
        {
            Insertion => new W.CellInsertion(),
            Deletion => new W.CellDeletion(),
            _ => null,
        }, context) : null;

    private OpenXmlElement? Write(string id, W.TrackChangeType? element, DocxWriteContext context)
    {
        if (element is null) return null;
        var change = context.Document.Changes.Find(id)!;
        element.Id = context.Revisions.Fresh().ToString(CultureInfo.InvariantCulture);
        element.Author = change.Author;
        element.Date = change.Date.UtcDateTime;
        return element;
    }

    private readonly record struct TrackChangeKind(W.TrackChangeType Element, bool Inserted);
}
