using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Forms;
using PulseOffice.Document.Tables;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

using TableRow = PulseOffice.Documents.Blocks.TableRow;
using TableCell = PulseOffice.Documents.Blocks.TableCell;

internal sealed class OdtInlineWriter(
    OdtCharacterCodec characters,
    OdtFieldTable fields,
    IDirectFormatting direct,
    OdtStyleNames names,
    IOdfParagraphText text,
    OdtMarkWriter marks,
    OdtContentControls controls,
    PulseOffice.Documents.Controls.IContentControlCatalog catalog,
    IMarkOrder order) : OdtXml
{
    public void Write(XElement paragraph, ParagraphBlock block, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var runs = block.Content.Runs.Count > 0 || block.Text.Length == 0 ? block.Content.Runs : [new TextRun(block.Text)];
        var pending = order.Ordered(block.Marks).ToList();
        var markIndex = 0;
        var offset = 0;
        var open = new Stack<(string Id, XElement Element)>();
        XElement Target() => open.Count > 0 ? open.Peek().Element : paragraph;

        var marked = pending.OfType<ObjectMark>().Select(mark => mark.ObjectId).ToHashSet(StringComparer.Ordinal);
        foreach (var item in session.Document.Objects.AnchoredTo(block.Id).Where(item => !marked.Contains(item.Id)))
            paragraph.Add(marks.Unmarked(item, sink, session, blocks));

        var started = pending.OfType<ContentControlMark>().Where(mark => mark.Edge == MarkEdge.Start).Select(mark => mark.ControlId).ToHashSet(StringComparer.Ordinal);
        foreach (var continued in pending.OfType<ContentControlMark>().Where(mark => mark.Edge == MarkEdge.End && !started.Contains(mark.ControlId)))
        {
            if (catalog.Find(session.Document, continued.ControlId) is not { } span) continue;
            var element = controls.Element(continued.ControlId, span.Control);
            Target().Add(element);
            open.Push((continued.ControlId, element));
        }

        void Control(ContentControlMark mark)
        {
            if (mark.Edge == MarkEdge.Start)
            {
                var element = controls.Element(mark.ControlId, mark.Control ?? new PulseOffice.Documents.Controls.ContentControl());
                Target().Add(element);
                open.Push((mark.ControlId, element));
                return;
            }
            if (open.All(entry => entry.Id != mark.ControlId)) return;
            while (open.Count > 0 && open.Pop().Id != mark.ControlId) { }
        }

        void Flush(int upTo)
        {
            while (markIndex < pending.Count && pending[markIndex].Offset <= upTo)
            {
                if (pending[markIndex] is ContentControlMark control) Control(control);
                else foreach (var node in marks.Write(pending[markIndex], block.Id, sink, session, blocks)) Target().Add(node);
                markIndex++;
            }
        }

        foreach (var run in runs)
        {
            var start = offset;
            var end = offset + run.Text.Length;
            if (run.Field != TextFieldKind.None)
            {
                Flush(start);
                Target().Add(Segment(run, run.Text, sink, session, isField: true));
                offset = end;
                continue;
            }

            var cursor = start;
            while (cursor < end)
            {
                Flush(cursor);
                var next = markIndex < pending.Count ? Math.Min(end, pending[markIndex].Offset) : end;
                Target().Add(Segment(run, run.Text[(cursor - start)..(next - start)], sink, session, isField: false));
                cursor = next;
            }
            offset = end;
        }

        Flush(int.MaxValue);
    }

    public IReadOnlyList<XAttribute> MarkAttributes(ParagraphBlock block, OdtWriteSession session)
    {
        if (block.Text.Length > 0 || block.Content.Runs is not [{ Text.Length: 0 } run]) return [];
        var properties = direct.Run(run);
        if (properties.FontFace is { } font) session.Fonts.Add(font);
        return [.. characters.Write(properties)];
    }

    private object? Segment(TextRun run, string value, OdtStyleSink sink, OdtWriteSession session, bool isField)
    {
        if (value.Length == 0 && !isField) return null;
        var properties = direct.Run(run);
        if (properties.FontFace is { } font) session.Fonts.Add(font);
        var attributes = characters.Write(properties).ToList();
        var parent = run.StyleName is null ? null : names.Encode(run.StyleName);
        var styleName = attributes.Count > 0
            ? sink.Register("text", parent, [new XElement(Style + "text-properties", attributes)], "T")
            : parent;

        IEnumerable<XNode> body = isField && fields.Build(run, value, session) is { } field
            ? [field]
            : Literal(value);

        XElement? wrapper = styleName is null ? null : new XElement(Text + "span", new XAttribute(Text + "style-name", styleName), body);
        if (run.Ruby is { Length: > 0 } ruby && !isField)
            wrapper = new XElement(Text + "ruby", new XElement(Text + "ruby-base", wrapper is null ? body : [wrapper]), new XElement(Text + "ruby-text", ruby));
        if (run.Hyperlink is { } link)
        {
            var anchor = new XElement(Text + "a", new XAttribute(Xlink + "type", "simple"), new XAttribute(Xlink + "href", link));
            if (run.HyperlinkTip is { Length: > 0 } tip) anchor.Add(new XAttribute(Office + "title", tip));
            if (session.Document.Styles.Character.Find(PulseOffice.Documents.Styles.DefaultStyleNames.VisitedInternetLink) is not null)
                anchor.Add(new XAttribute(Text + "visited-style-name", names.Encode(PulseOffice.Documents.Styles.DefaultStyleNames.VisitedInternetLink)));
            if (run.HyperlinkFrame is { Length: > 0 } frame) anchor.Add(new XAttribute(Office + "target-frame-name", frame), new XAttribute(Xlink + "show", frame == "_blank" ? "new" : "replace"));
            anchor.Add(wrapper is null ? body : [wrapper]);
            return anchor;
        }

        return wrapper is not null ? wrapper : body.ToList();
    }

    private IEnumerable<XNode> Literal(string value)
    {
        if (!value.EndsWith(' ')) return text.Paragraph(value).Nodes().ToList();
        var trimmed = value.TrimEnd(' ');
        var spaces = value.Length - trimmed.Length;
        List<XNode> nodes = trimmed.Length == 0 ? [] : [.. text.Paragraph(trimmed).Nodes()];
        var element = new XElement(Text + "s");
        if (spaces > 1) element.Add(new XAttribute(Text + "c", spaces));
        nodes.Add(element);
        return nodes;
    }
}

internal sealed class OdtMarkWriter(OdtCommentWriter comments, OdtNoteWriter notes, OdtObjectWriter objects) : OdtXml
{
    public XElement? Unmarked(AnchoredObject item, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks) =>
        objects.Write(item, sink, session, blocks);

    public IEnumerable<XNode> Write(InlineMark mark, string paragraphId, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        switch (mark)
        {
            case BookmarkMark bookmark:
                yield return new XElement(Text + (bookmark.Edge switch { MarkEdge.Start => "bookmark-start", MarkEdge.End => "bookmark-end", _ => "bookmark" }),
                    new XAttribute(Text + "name", bookmark.Name));
                break;
            case EditableRangeMark editable:
                yield return new XElement(Pt + (editable.Edge switch { MarkEdge.Start => "editable-range-start", MarkEdge.End => "editable-range-end", _ => "editable-range" }),
                    new XAttribute(Pt + "id", editable.RangeId), new XAttribute(Pt + "editor", editable.Editor));
                break;
            case ChangeMark change:
                yield return new XElement(Text + (change.Edge switch { MarkEdge.Start => "change-start", MarkEdge.End => "change-end", _ => "change" }),
                    new XAttribute(Text + "change-id", change.ChangeId));
                break;
            case CommentMark comment:
                foreach (var node in comments.Write(comment, sink, session, blocks)) yield return node;
                break;
            case NoteMark note when notes.Write(note, sink, session, blocks) is { } element:
                yield return element;
                break;
            case ObjectMark item when objects.Write(item.ObjectId, sink, session, blocks) is { } frame:
                yield return frame;
                break;
            case IndexEntryMark index:
                yield return Index(index, session);
                break;
            case FieldCodeMark field:
                yield return FieldCode(field);
                break;
        }
    }

    private XElement FieldCode(FieldCodeMark mark)
    {
        var element = new XElement(Pt + "field-code",
            new XAttribute(Pt + "field-id", mark.FieldId),
            new XAttribute(Pt + "part", mark.Part.ToString().ToLowerInvariant()));
        if (mark.Code.Length > 0) element.Add(new XAttribute(Pt + "code", mark.Code));
        if (mark.Data is { Length: > 0 } data) element.Add(new XAttribute(Pt + "data", data));
        if (mark.Locked) element.Add(new XAttribute(Pt + "locked", "true"));
        return element;
    }

    private XElement Index(IndexEntryMark mark, OdtWriteSession session)
    {
        var kind = mark.Index switch
        {
            "alphabetical" => "alphabetical-index-mark",
            "toc" or "table-of-contents" => "toc-mark",
            _ => "user-index-mark",
        };
        var element = mark.Edge switch
        {
            MarkEdge.Start => new XElement(Text + (kind + "-start"), new XAttribute(Text + "id", session.IndexId(mark.Key, true)), new XAttribute(Pt + "entry", mark.Entry)),
            MarkEdge.End => new XElement(Text + (kind + "-end"), new XAttribute(Text + "id", session.IndexId(mark.Key, false))),
            _ => new XElement(Text + kind, new XAttribute(Text + "string-value", mark.Entry)),
        };
        if (kind == "alphabetical-index-mark" && mark.Edge != MarkEdge.End)
        {
            if (mark.Key1 is { } key1) element.Add(new XAttribute(Text + "key1", key1));
            if (mark.Key2 is { } key2) element.Add(new XAttribute(Text + "key2", key2));
        }
        if (kind != "toc-mark" && mark.Edge != MarkEdge.End)
        {
            if (mark.MainEntry) element.Add(new XAttribute((kind == "alphabetical-index-mark" ? Text : Pt) + "main-entry", "true"));
            if (mark.Italic) element.Add(new XAttribute(Pt + "italic-page", "true"));
            if (mark.SeeAlso is { Length: > 0 } see) element.Add(new XAttribute(Pt + "see-also", see));
        }
        if (kind == "user-index-mark" && mark.Edge != MarkEdge.End) element.Add(new XAttribute(Text + "index-name", mark.Index));
        if (kind == "toc-mark" && mark.Index != "toc") element.Add(new XAttribute(Pt + "index", mark.Index));
        if (kind == "toc-mark" && mark.Edge != MarkEdge.End && mark.Level is { } level)
            element.Add(new XAttribute(Text + "outline-level", level.ToString(CultureInfo.InvariantCulture)));
        return element;
    }
}

internal sealed class OdtCommentWriter : OdtXml
{
    private readonly RecordedMoments _moments = new();

    public IEnumerable<XNode> Write(CommentMark mark, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        if (mark.Edge == MarkEdge.End)
        {
            yield return new XElement(Office + "annotation-end", new XAttribute(Office + "name", mark.CommentId));
            yield break;
        }

        if (session.Document.Comments.Find(mark.CommentId) is not { } comment) yield break;
        var annotation = Annotation(comment, sink, session, blocks);
        if (mark.Edge == MarkEdge.Point) annotation.Add(new XAttribute(Pt + "point", "true"));
        yield return annotation;
        foreach (var reply in session.Document.Comments.Thread(comment.Id).Skip(1))
            yield return Annotation(reply, sink, session, blocks);
    }

    private XElement Annotation(Comment comment, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var annotation = new XElement(Office + "annotation", new XAttribute(Office + "name", comment.Id));
        if (comment.ParentId is { } parent) annotation.Add(new XAttribute(Loext + "parent-name", parent));
        annotation.Add(new XAttribute(Loext + "resolved", comment.Resolved ? "true" : "false"));
        annotation.Add(new XElement(Dc + "creator", comment.Author));
        annotation.Add(new XElement(Dc + "date", _moments.WriteUnzoned(comment.Date)));
        if (comment.Initials is { } initials) annotation.Add(new XElement(Meta + "creator-initials", initials));
        blocks.Write(annotation, comment.Content.Blocks, sink, session);
        return annotation;
    }
}

internal sealed class OdtNoteWriter(OdtVocabulary vocabulary, PulseOffice.Documents.Annotations.INoteCitations citations) : OdtXml
{
    public XElement? Write(NoteMark mark, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        if (session.Document.Notes.Find(mark.NoteId) is not { } note) return null;
        var citation = new XElement(Text + "note-citation", note.Citation ?? session.Citation(note.Id, citations.Of));
        if (note.Citation is { } label) citation.Add(new XAttribute(Text + "label", label));
        var body = new XElement(Text + "note-body");
        blocks.Write(body, note.Content.Blocks, sink, session);
        return new XElement(Text + "note",
            new XAttribute(Text + "id", note.Id),
            new XAttribute(Text + "note-class", vocabulary.NoteClass.Token(note.Kind)),
            citation,
            body);
    }
}
