using System.Globalization;
using System.Text;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

using TableRow = PulseOffice.Documents.Blocks.TableRow;
using TableCell = PulseOffice.Documents.Blocks.TableCell;

internal sealed class OdtInlineReader(
    OdtStyleLookup styles,
    OdtFieldTable fields,
    IDirectFormatting direct,
    OdtCommentReader comments,
    OdtNoteReader notes,
    OdtObjectReader objects,
    OdtContentControls controls,
    OdtLegacyFormFields forms) : OdtXml
{
    private sealed record Format(CharacterProperties Properties, string? Style, string? Link)
    {
        public string? Ruby { get; init; }

        public string? Tip { get; init; }

        public string? Frame { get; init; }
    }

    private sealed class Builder
    {
        public readonly List<(StringBuilder Text, Format Format, TextFieldKind Field, string? Argument, FieldDetail? Detail, bool? Hidden)> Segments = [];
        public readonly List<InlineMark> Marks = [];
        public int Length;
        public bool Collapsible = true;
        public readonly Stack<string> OpenForms = new();
    }

    public (IReadOnlyList<TextRun> Runs, IReadOnlyList<InlineMark> Marks) Read(
        XElement paragraph, string paragraphId, CharacterProperties paragraphCharacter, OdtReadContext context, OdtBlockReader blocks)
    {
        var builder = new Builder();
        Walk(paragraph, new Format(paragraphCharacter, null, null), builder, paragraphId, context, blocks);
        while (builder.OpenForms.TryPop(out var open)) builder.Marks.Add(new ContentControlMark(builder.Length, open, MarkEdge.End));

        var runs = builder.Segments
            .Where(segment => segment.Text.Length > 0 || segment.Field != TextFieldKind.None)
            .Select(segment =>
            {
                var run = Run(segment.Text.ToString(), segment.Format, segment.Field, segment.Argument);
                return run with { FieldDetail = segment.Detail, Hidden = segment.Hidden ?? run.Hidden };
            })
            .ToList();
        return (runs, builder.Marks);
    }

    private TextRun Run(string text, Format format, TextFieldKind field, string? argument)
    {
        var run = direct.Apply(new TextRun(text) { StyleName = format.Style, Hyperlink = format.Link, HyperlinkTip = format.Link is null ? null : format.Tip, HyperlinkFrame = format.Link is null ? null : format.Frame, Field = field, FieldArgument = argument, Ruby = format.Ruby }, format.Properties);
        var properties = format.Properties;
        var flags = RunOverrides.None;
        if (properties.Bold == false) flags |= RunOverrides.Bold;
        if (properties.Italic == false) flags |= RunOverrides.Italic;
        if (properties.Underline == false) flags |= RunOverrides.Underline;
        if (properties.Strikethrough == false) flags |= RunOverrides.Strikethrough;
        if (properties.DoubleUnderline == false) flags |= RunOverrides.DoubleUnderline;
        if (properties.Overline == false) flags |= RunOverrides.Overline;
        if (properties.Shadow == false) flags |= RunOverrides.Shadow;
        if (properties.Outline == false) flags |= RunOverrides.Outline;
        if (properties.SmallCaps == false) flags |= RunOverrides.SmallCaps;
        if (properties.Baseline == TextBaseline.Normal) flags |= RunOverrides.Baseline;
        return run with { Explicit = flags };
    }

    private void Append(Builder builder, Format format, string value, bool collapse)
    {
        var last = builder.Segments.Count > 0 ? builder.Segments[^1] : default;
        StringBuilder target;
        if (builder.Segments.Count > 0 && last.Field == TextFieldKind.None && last.Format == format) target = last.Text;
        else
        {
            target = new StringBuilder();
            builder.Segments.Add((target, format, TextFieldKind.None, null, null, null));
        }

        foreach (var c in value)
        {
            if (collapse && c is ' ' or '\t' or '\r' or '\n')
            {
                if (builder.Collapsible) continue;
                target.Append(' ');
                builder.Length++;
                builder.Collapsible = true;
                continue;
            }

            target.Append(c);
            builder.Length++;
            builder.Collapsible = false;
        }
    }

    private void Walk(XElement element, Format format, Builder builder, string paragraphId, OdtReadContext context, OdtBlockReader blocks)
    {
        if (context.Depth > OdtReadContext.MaximumDepth) return;
        context.Depth++;
        try
        {
            WalkNodes(element, format, builder, paragraphId, context, blocks);
        }
        finally
        {
            context.Depth--;
        }
    }

    private void WalkNodes(XElement element, Format format, Builder builder, string paragraphId, OdtReadContext context, OdtBlockReader blocks)
    {
        foreach (var node in element.Nodes())
        {
            if (node is XText text)
            {
                Append(builder, format, text.Value, collapse: true);
                continue;
            }

            if (node is not XElement child) continue;
            var name = child.Name;

            if (name == Text + "span" && !fields.Preserves(child))
            {
                var automatic = styles.TextStyle((string?)child.Attribute(Text + "style-name"), context);
                Walk(child, format with { Properties = automatic.Character.Over(format.Properties), Style = automatic.Parent ?? format.Style }, builder, paragraphId, context, blocks);
            }
            else if (name == Text + "ruby")
            {
                var ruby = (string?)child.Element(Text + "ruby-text") is { Length: > 0 } annotation ? annotation : null;
                if (child.Element(Text + "ruby-base") is { } rubyBase) Walk(rubyBase, format with { Ruby = ruby }, builder, paragraphId, context, blocks);
            }
            else if (name == Text + "a")
            {
                if ((string?)child.Attribute(Xlink + "href") is not { Length: > 0 } || child.Value.Length == 0 && !child.Descendants().Any(item => item.Name.Namespace == Draw))
                    context.Losses.Add(OdtReadLosses.EmptyLinks);
                var inner = format with { Link = (string?)child.Attribute(Xlink + "href") ?? format.Link, Tip = (string?)child.Attribute(Office + "title") is { Length: > 0 } title ? title : format.Tip, Frame = (string?)child.Attribute(Office + "target-frame-name") is { Length: > 0 } frame ? frame : (string?)child.Attribute(Xlink + "show") == "new" ? "_blank" : format.Frame };
                if ((string?)child.Attribute(Text + "style-name") is { } linkStyle && styles.TextStyle(linkStyle, context) is { } linkFormat && linkFormat.Parent is { } parentStyle && format.Style is null && parentStyle != PulseOffice.Documents.Styles.DefaultStyleNames.InternetLink)
                    inner = inner with { Style = parentStyle };
                Walk(child, inner, builder, paragraphId, context, blocks);
            }
            else if (name == Text + "s")
            {
                var count = context.TakeSpaces(int.TryParse((string?)child.Attribute(Text + "c"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var c) ? Math.Clamp(c, 1, 100_000) : 1);
                Append(builder, format, new string(' ', count), collapse: false);
                builder.Collapsible = false;
            }
            else if (name == Text + "tab") Append(builder, format, "\t", collapse: false);
            else if (name == Text + "line-break") Append(builder, format, "\n", collapse: false);
            else if (name == Text + "soft-page-break" || name.Namespace == Office && name.LocalName != "annotation" && name.LocalName != "annotation-end") { }
            else if (fields.Read(child, context.Document, context.Automatic) is { } field)
            {
                bool? hidden = field.Kind is TextFieldKind.HiddenText or TextFieldKind.HiddenParagraph ? (string?)child.Attribute(Text + "is-hidden") == "true" : null;
                var content = fields.Shown(child);
                var shown = field.Kind == TextFieldKind.HiddenParagraph && content.Length == 0 ? PulseOffice.Documents.Fields.ConditionalFieldSource.HiddenParagraphMark : content;
                builder.Segments.Add((new StringBuilder(shown), format, field.Kind, field.Argument, field.Detail, hidden));
                builder.Length += shown.Length;
                builder.Collapsible = false;
            }
            else if (name == Text + "bookmark" || name == Text + "bookmark-start" || name == Text + "bookmark-end")
            {
                var edge = name.LocalName switch { "bookmark-start" => MarkEdge.Start, "bookmark-end" => MarkEdge.End, _ => MarkEdge.Point };
                builder.Marks.Add(new BookmarkMark(builder.Length, (string?)child.Attribute(Text + "name") ?? string.Empty, edge));
            }
            else if (name == Pt + "editable-range-start" || name == Pt + "editable-range-end" || name == Pt + "editable-range")
            {
                var edge = name.LocalName switch { "editable-range-start" => MarkEdge.Start, "editable-range-end" => MarkEdge.End, _ => MarkEdge.Point };
                builder.Marks.Add(new EditableRangeMark(builder.Length, (string?)child.Attribute(Pt + "id") ?? string.Empty, edge)
                {
                    Editor = (string?)child.Attribute(Pt + "editor") is { Length: > 0 } editor ? editor : EditableRangeMark.Everyone,
                });
            }
            else if (name == Pt + "field-code" && Enum.TryParse<FieldCodePart>((string?)child.Attribute(Pt + "part"), true, out var part) && Enum.IsDefined(part)
                     && (string?)child.Attribute(Pt + "field-id") is { Length: > 0 } fieldId)
            {
                builder.Marks.Add(new FieldCodeMark(builder.Length, fieldId, part, (string?)child.Attribute(Pt + "code") ?? string.Empty)
                {
                    Data = part == FieldCodePart.Begin ? (string?)child.Attribute(Pt + "data") : null,
                    Locked = part == FieldCodePart.Begin && (string?)child.Attribute(Pt + "locked") == "true",
                });
            }
            else if (name == Text + "change-start" || name == Text + "change-end" || name == Text + "change")
            {
                var edge = name.LocalName switch { "change-start" => MarkEdge.Start, "change-end" => MarkEdge.End, _ => MarkEdge.Point };
                builder.Marks.Add(new ChangeMark(builder.Length, (string?)child.Attribute(Text + "change-id") ?? string.Empty, edge));
            }
            else if (name == Office + "annotation")
            {
                if (comments.Read(child, context, blocks) is { } mark) builder.Marks.Add(mark with { Offset = builder.Length });
            }
            else if (name == Office + "annotation-end")
            {
                if ((string?)child.Attribute(Office + "name") is { } endedName)
                {
                    var ended = context.CommentNames.GetValueOrDefault(endedName, endedName);
                    context.EndedComments.Add(ended);
                    builder.Marks.Add(new CommentMark(builder.Length, ended, MarkEdge.End));
                }
            }
            else if (name == Text + "note")
            {
                if (notes.Read(child, context, blocks) is { } noteId) builder.Marks.Add(new NoteMark(builder.Length, noteId));
            }
            else if (child.Name == controls.Name)
            {
                var controlId = controls.Id(child) is { Length: > 0 } stored ? stored : context.Document.NextId("cc");
                context.Document.Ids.Reserve(controlId);
                builder.Marks.Add(new ContentControlMark(builder.Length, controlId, MarkEdge.Start) { Control = controls.Read(child) });
                Walk(child, format, builder, paragraphId, context, blocks);
                builder.Marks.Add(new ContentControlMark(builder.Length, controlId, MarkEdge.End));
            }
            else if (controls.IsItem(child)) { }
            else if (name == forms.Point || name == forms.Start)
            {
                if (forms.Read(child) is not { } form) continue;
                var formId = context.Document.NextId("cc");
                context.Document.Ids.Reserve(formId);
                builder.Marks.Add(new ContentControlMark(builder.Length, formId, MarkEdge.Start) { Control = form.Control });
                if (name == forms.Start)
                {
                    builder.OpenForms.Push(formId);
                    continue;
                }
                if (form.Shown is { Length: > 0 } shown) Append(builder, format, shown, collapse: false);
                builder.Marks.Add(new ContentControlMark(builder.Length, formId, MarkEdge.End));
            }
            else if (name == forms.End)
            {
                if (builder.OpenForms.TryPop(out var openForm)) builder.Marks.Add(new ContentControlMark(builder.Length, openForm, MarkEdge.End));
            }
            else if (objects.Handles(child))
            {
                if (objects.Read(child, paragraphId, context, blocks) is { } objectId) builder.Marks.Add(new ObjectMark(builder.Length, objectId));
            }
            else if (IndexMark(child, builder, paragraphId, context)) { }
            else if (name.Namespace == Text || name.Namespace == Loext || name.Namespace == Officeooo)
            {
                Walk(child, format, builder, paragraphId, context, blocks);
            }
        }
    }

    private bool IndexMark(XElement element, Builder builder, string paragraphId, OdtReadContext context)
    {
        var local = element.Name.LocalName;
        if (element.Name.Namespace != Text) return false;
        var kindName = local.EndsWith("-start", StringComparison.Ordinal) ? local[..^6] : local.EndsWith("-end", StringComparison.Ordinal) ? local[..^4] : local;
        if (kindName is not ("alphabetical-index-mark" or "toc-mark" or "user-index-mark")) return false;

        var index = kindName switch
        {
            "alphabetical-index-mark" => "alphabetical",
            "toc-mark" => (string?)element.Attribute(Pt + "index") ?? "toc",
            _ => (string?)element.Attribute(Text + "index-name") ?? "user",
        };
        var id = (string?)element.Attribute(Text + "id") ?? string.Empty;
        int? level = kindName == "toc-mark" && int.TryParse((string?)element.Attribute(Text + "outline-level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var outline)
            ? Math.Clamp(outline, 1, 10)
            : null;

        if (local.EndsWith("-start", StringComparison.Ordinal))
        {
            var entry = (string?)element.Attribute(Pt + "entry");
            builder.Marks.Add(Emphasis(new IndexEntryMark(builder.Length, entry ?? string.Empty, MarkEdge.Start) { Index = index, Key1 = Key(element, "key1"), Key2 = Key(element, "key2"), Level = level }, element));
            if (entry is null) context.OpenIndexMarks[id] = (paragraphId, builder.Length, index);
        }
        else if (local.EndsWith("-end", StringComparison.Ordinal))
        {
            var start = builder.Marks.OfType<IndexEntryMark>().LastOrDefault(mark => mark.Edge == MarkEdge.Start && mark.Index == index);
            var entry = start?.Entry ?? string.Empty;
            if (context.OpenIndexMarks.Remove(id, out var open) && open.ParagraphId == paragraphId && start is not null)
            {
                entry = Collected(builder)[open.Offset..builder.Length];
                var position = builder.Marks.IndexOf(start);
                builder.Marks[position] = start with { Entry = entry };
            }
            builder.Marks.Add(new IndexEntryMark(builder.Length, entry, MarkEdge.End) { Index = index, Key1 = start?.Key1, Key2 = start?.Key2, Level = start?.Level, MainEntry = start?.MainEntry ?? false, Italic = start?.Italic ?? false, SeeAlso = start?.SeeAlso });
        }
        else
        {
            var value = ((string?)element.Attribute(Text + "string-value") ?? element.Value).Trim();
            var keys = new[] { Key(element, "key1"), Key(element, "key2") }.OfType<string>().ToList();
            if (value.Length == 0 && keys.Count > 0)
            {
                value = keys[^1];
                keys.RemoveAt(keys.Count - 1);
            }
            builder.Marks.Add(Emphasis(new IndexEntryMark(builder.Length, value, MarkEdge.Point) { Index = index, Key1 = keys.Count > 0 ? keys[0] : null, Key2 = keys.Count > 1 ? keys[1] : null, Level = level }, element));
        }
        return true;
    }

    private IndexEntryMark Emphasis(IndexEntryMark mark, XElement element) => mark with
    {
        MainEntry = (string?)element.Attribute(Text + "main-entry") == "true" || (string?)element.Attribute(Pt + "main-entry") == "true",
        Italic = (string?)element.Attribute(Pt + "italic-page") == "true",
        SeeAlso = (string?)element.Attribute(Pt + "see-also") is { Length: > 0 } see ? see : null,
    };

    private string? Key(XElement element, string name) => (string?)element.Attribute(Text + name) is { } key && key.Trim() is { Length: > 0 } trimmed ? trimmed : null;

    private string Collected(Builder builder) => string.Concat(builder.Segments.Select(segment => segment.Text.ToString()));
}

internal sealed class OdtCommentReader : OdtXml
{
    private readonly RecordedMoments _moments = new();

    public CommentMark? Read(XElement annotation, OdtReadContext context, OdtBlockReader blocks)
    {
        var name = (string?)annotation.Attribute(Office + "name");
        var id = context.Id(name, "c");
        if (name is { Length: > 0 }) context.CommentNames[name] = id;
        if ((string?)annotation.Attribute(Loext + "parent-name") is { Length: > 0 } parentName) context.CommentParents[id] = parentName;
        var content = new BlockContainer(annotation.Elements()
            .Where(child => child.Name.Namespace != Dc && child.Name.Namespace != Meta && child.Name.Namespace != Loext)
            .SelectMany(child =>
            {
                var list = new List<Block>();
                blocks.Read(child, context, null, list);
                return list;
            }));
        var comment = new Comment(id, (string?)annotation.Element(Dc + "creator") ?? string.Empty, Date((string?)annotation.Element(Dc + "date")), content)
        {
            Initials = (string?)annotation.Element(Meta + "creator-initials") ?? (string?)annotation.Element(Loext + "sender-initials"),
            Resolved = (string?)annotation.Attribute(Loext + "resolved") == "true",
        };
        context.Document.Comments.Add(comment);
        return new CommentMark(0, id, (string?)annotation.Attribute(Pt + "point") == "true" ? MarkEdge.Point : MarkEdge.Start);
    }

    public DateTimeOffset Date(string? value) => _moments.Read(value) ?? DateTimeOffset.MinValue;
}

internal sealed class OdtNoteReader(OdtVocabulary vocabulary) : OdtXml
{
    public string? Read(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var id = context.Id((string?)element.Attribute(Text + "id"), "ftn");
        var body = element.Element(Text + "note-body");
        var note = new Note(id, vocabulary.NoteClass.Value((string?)element.Attribute(Text + "note-class")),
            new BlockContainer(body is null ? [] : blocks.Read(body, context)))
        {
            Citation = (string?)element.Element(Text + "note-citation")?.Attribute(Text + "label"),
        };
        context.Document.Notes.Add(note);
        return id;
    }
}
