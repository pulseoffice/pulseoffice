using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Revisions;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.UI.Scripting;

public sealed partial class FolioFacade
{
    public string ParagraphInfo(double number) => Read(() => services.Reader.Paragraph(Existing(number), (int)Math.Round(number)));

    public string TableInfo(double table) => Read(() => services.Reader.Table(TableAt(table)));

    public string Objects() => Read(() => services.Reader.Objects(Open().Document));

    public string Comments() => Read(() => services.Reader.Comments(Open().Document, Paragraphs()));

    public string Notes() => Read(() => services.Reader.Notes(Open().Document));

    public string Changes() => Read(() => services.Reader.Changes(Open().Document));

    public string Fields() => Read(() => services.Reader.Fields(StoryParagraphs()));

    public string Hyperlinks() => Read(() => services.Reader.Hyperlinks(AllParagraphs()));

    public string RangeLinks() => Read(() => services.RangeLinkText.Json(services.RangeLinks.Links(Open().Document)));

    public bool SetRangeLinkRefresh(double link, string refresh)
    {
        Change(() =>
        {
            var editor = Writable();
            var chosen = services.RangeLinkText.Refreshing(services.RangeLinks.Links(editor.Document), link, refresh);
            services.RangeLinks.Relink(editor, new Dictionary<string, PulseOffice.Document.Embedding.SheetRangeLink?> { [chosen.Id] = chosen.Link });
        });
        return true;
    }

    public string ContentControls() => Read(() => services.Reader.ContentControls(AllParagraphs()));

    public string PageStyles() => Read(() => services.Reader.PageStyles(Open().Document));

    public string Sections() => Read(() => services.Reader.Sections(Open().Document));

    public string StyleInfo(string family, string name) => Read(() => services.Reader.Style(Open().Document, family, name));

    public string DocumentInfo() => Read(() => services.Reader.Document(Open().Document));

    public int CommentCount => Read(() => Editor()?.Document.Comments.All.Count ?? 0);

    public int NoteCount => Read(() => Editor()?.Document.Notes.All.Count ?? 0);

    public int ObjectCount => Read(() => Editor()?.Document.Objects.All.Count ?? 0);

    public string AddComment(double paragraph, double start, double end, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The comment text is empty.", nameof(text));
        var id = string.Empty;
        Change(() =>
        {
            var editor = Writable();
            var block = Existing(paragraph);
            var from = Offset(start, nameof(start), 0, block, paragraph);
            var to = Offset(end, nameof(end), from, block, paragraph);
            var before = editor.Document.Comments.All.Select(comment => comment.Id).ToHashSet(StringComparer.Ordinal);
            var signature = services.Author.Sign();
            editor.Change(() => editor.Services.Editor.AddComment(editor.Document, editor.History, DocumentRange.In(block.Id, from, to), signature.Author, signature.Date, text));
            id = editor.Document.Comments.All.FirstOrDefault(comment => !before.Contains(comment.Id))?.Id ?? string.Empty;
        });
        return id;
    }

    public bool ReplyComment(string id, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The reply text is empty.", nameof(text));
        Change(() =>
        {
            var editor = Writable();
            ExistingComment(editor, id);
            var signature = services.Author.Sign();
            editor.Change(() => services.CommentEditing.Reply(editor.Document, editor.History, id, signature.Author, signature.Date, text));
        });
        return true;
    }

    public bool EditComment(string id, string text)
    {
        Change(() =>
        {
            var editor = Writable();
            ExistingComment(editor, id);
            editor.Change(() => services.CommentEditing.Edit(editor.Document, editor.History, id, text ?? string.Empty));
        });
        return true;
    }

    public bool ResolveComment(string id, bool resolved)
    {
        Change(() =>
        {
            var editor = Writable();
            ExistingComment(editor, id);
            editor.Change(() => services.CommentEditing.Resolve(editor.Document, editor.History, [id], resolved));
        });
        return true;
    }

    public bool DeleteComment(string id)
    {
        Change(() =>
        {
            var editor = Writable();
            ExistingComment(editor, id);
            editor.Change(() => services.CommentEditing.Delete(editor.Document, editor.History, [id]));
        });
        return true;
    }

    public bool InsertNote(string kind, string text)
    {
        var noteKind = (kind ?? string.Empty).ToLowerInvariant() switch
        {
            "footnote" => NoteKind.Footnote,
            "endnote" => NoteKind.Endnote,
            _ => throw new ArgumentException($"'{kind}' is not a note kind. Use footnote or endnote.", nameof(kind)),
        };
        Change(() =>
        {
            var editor = AtCursor();
            if (!editor.InsertAfterSelection((writer, at) => writer.InsertNote(editor.Document, editor.History, at, noteKind, text ?? string.Empty), "insert-note"))
                throw new InvalidOperationException("A note cannot be inserted at the cursor.");
        });
        return true;
    }

    public bool DeleteNote(double number)
    {
        Change(() =>
        {
            var editor = Writable();
            var note = Numbered(editor.Document.Notes.All, number, "note");
            editor.Change(() => editor.Services.Editor.RemoveNote(editor.Document, editor.History, note.Id));
        });
        return true;
    }

    public bool AcceptChange(double number) => ResolveOne(number, RevisionVerdict.Accept);

    public bool RejectChange(double number) => ResolveOne(number, RevisionVerdict.Reject);

    public bool DeleteObject(double number)
    {
        Change(() =>
        {
            var editor = Writable();
            var item = Numbered(editor.Document.Objects.All, number, "object");
            editor.Change(() => editor.Services.Editor.RemoveObject(editor.Document, editor.History, item.Id));
        });
        return true;
    }

    public bool PlaceObject(double number, double xCm, double yCm, double widthCm, double heightCm)
    {
        var x = Centimeters(xCm, nameof(xCm), allowNegative: true);
        var y = Centimeters(yCm, nameof(yCm), allowNegative: true);
        var width = Centimeters(widthCm, nameof(widthCm), allowNegative: false);
        var height = Centimeters(heightCm, nameof(heightCm), allowNegative: false);
        Change(() =>
        {
            var editor = Writable();
            var item = Numbered(editor.Document.Objects.All, number, "object");
            editor.Change(() => editor.Services.Editor.ChangeObject(editor.Document, editor.History, item.Id, target =>
            {
                target.Placement = target.Placement with { X = x, Y = y };
                target.Size = new DocumentSize(width, height);
            }));
        });
        return true;
    }

    public bool SetObjectWrap(double number, string wrap)
    {
        if (!Enum.TryParse<WrapMode>(wrap, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
            throw new ArgumentException($"'{wrap}' is not a wrap mode. Use one of: {string.Join(", ", Enum.GetNames<WrapMode>())}.", nameof(wrap));
        Change(() =>
        {
            var editor = Writable();
            var item = Numbered(editor.Document.Objects.All, number, "object");
            editor.Change(() => editor.Services.Editor.ChangeObject(editor.Document, editor.History, item.Id, target => target.Wrap = mode));
        });
        return true;
    }

    private bool ResolveOne(double number, RevisionVerdict verdict)
    {
        Change(() =>
        {
            var editor = Writable();
            if (!editor.Services.Guard.CanResolveChanges(editor.Document))
                throw new InvalidOperationException("Tracked changes cannot be accepted or rejected: the document or its change tracking is protected.");
            var change = Numbered(editor.Document.Changes.All, number, "tracked change");
            services.Revisions.Resolve(editor.Document, editor.History, [change.Id], verdict);
            editor.Normalize();
            editor.Refresh();
        });
        return true;
    }

    private T Numbered<T>(IReadOnlyList<T> items, double number, string what)
    {
        var index = Whole(number, what) - 1;
        return index >= 0 && index < items.Count
            ? items[index]
            : throw new ArgumentOutOfRangeException(what, $"There is no {what} {Number(number)}: the document has {items.Count}, numbered from 1.");
    }

    private void ExistingComment(FolioEditor editor, string id)
    {
        if (string.IsNullOrEmpty(id) || editor.Document.Comments.Find(id) is null)
            throw new ArgumentException($"There is no comment '{id}': Comments() lists their ids.", nameof(id));
    }

    private Twip Centimeters(double value, string name, bool allowNegative)
    {
        if (!double.IsFinite(value) || (!allowNegative && value <= 0) || Math.Abs(value) > 600)
            throw new ArgumentOutOfRangeException(name, $"{name} must be a length in centimetres{(allowNegative ? string.Empty : " greater than 0")}, not {Number(value)}.");
        return Twip.FromCentimeters(value);
    }

    private TableBlock TableAt(double table)
    {
        var tables = Tables();
        var index = Whole(table, nameof(table)) - 1;
        return index >= 0 && index < tables.Count
            ? tables[index]
            : throw new ArgumentOutOfRangeException(nameof(table), $"There is no table {Number(table)}: the document has {tables.Count} tables, numbered from 1.");
    }

}
