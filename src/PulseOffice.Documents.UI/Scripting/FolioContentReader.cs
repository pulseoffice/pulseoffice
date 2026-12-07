using System.Text.Json;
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

public sealed class FolioContentReader(IBlockTree tree, PulseOffice.Exchange.Description.IContentDescriber describer, PulseOffice.Documents.Commenting.ICommentAnchors commentAnchors)
{
    private readonly JsonSerializerOptions _json = new() { WriteIndented = false };

    public string Paragraph(ParagraphBlock paragraph, int number)
    {
        var description = describer.Paragraph(paragraph.Content);
        description["number"] = number;
        description["marks"] = paragraph.Marks.Select(mark => mark.GetType().Name.Replace("Mark", string.Empty, StringComparison.Ordinal)).ToList();
        return Json(description);
    }

    public string Table(TableBlock block)
    {
        return Json(new Dictionary<string, object?>
        {
            ["name"] = block.Name,
            ["style"] = block.StyleName,
            ["headerRows"] = block.HeaderRows,
            ["rows"] = block.Rows.Count,
            ["columns"] = block.Columns.Count,
            ["columnWidthsCm"] = block.Columns.Select(describer.Centimeters).ToList(),
            ["cells"] = block.Rows.Select((row, r) => row.Cells.Select((cell, c) => new Dictionary<string, object?>
            {
                ["row"] = r + 1,
                ["column"] = c + 1,
                ["text"] = string.Join('\n', tree.Paragraphs(cell.Content).Select(paragraph => paragraph.Text)),
                ["rowSpan"] = cell.RowSpan,
                ["columnSpan"] = cell.ColumnSpan,
                ["covered"] = cell.Covered,
                ["style"] = cell.StyleName,
                ["background"] = cell.Background is { } background ? $"#{background & 0xFFFFFF:X6}" : null,
                ["hasBorders"] = cell.Borders is not null,
                ["verticalAlign"] = cell.VerticalAlign.ToString(),
                ["protected"] = cell.Protected,
                ["formula"] = cell.Formula,
            }).ToList()).ToList(),
        });
    }

    public string Objects(TextDocument document)
    {
        return Json(document.Objects.All.Select((item, index) => ObjectDescription(item, index + 1)).ToList());
    }

    public string Comments(TextDocument document, IReadOnlyList<ParagraphBlock> paragraphs)
    {
        var anchors = commentAnchors.All(document).ToDictionary(anchor => anchor.Comment.Id, StringComparer.Ordinal);
        var numbers = ParagraphNumbers(paragraphs);
        return Json(document.Comments.All.Select((comment, index) => new Dictionary<string, object?>
        {
            ["number"] = index + 1,
            ["id"] = comment.Id,
            ["author"] = comment.Author,
            ["date"] = comment.Date,
            ["text"] = string.Join('\n', tree.Paragraphs(comment.Content).Select(paragraph => paragraph.Text)),
            ["replyTo"] = comment.ParentId,
            ["resolved"] = comment.Resolved,
            ["paragraph"] = anchors.TryGetValue(comment.Id, out var anchor) && numbers.TryGetValue(anchor.Start.ParagraphId, out var at) ? at : null,
            ["start"] = anchors.TryGetValue(comment.Id, out var from) ? from.Start.Offset : null,
            ["end"] = anchors.TryGetValue(comment.Id, out var to) && to.End.ParagraphId == to.Start.ParagraphId ? to.End.Offset : null,
        }).ToList());
    }

    public string Notes(TextDocument document)
    {
        var notes = document.Notes;
        return Json(new Dictionary<string, object?>
        {
            ["footnoteSettings"] = Settings(notes.FootnoteSettings),
            ["endnoteSettings"] = Settings(notes.EndnoteSettings),
            ["notes"] = notes.All.Select((note, index) => new Dictionary<string, object?>
            {
                ["number"] = index + 1,
                ["id"] = note.Id,
                ["kind"] = note.Kind.ToString(),
                ["citation"] = note.Citation,
                ["text"] = string.Join('\n', tree.Paragraphs(note.Content).Select(paragraph => paragraph.Text)),
            }).ToList(),
        });
    }

    public string Changes(TextDocument document)
    {
        var spans = ChangeTexts(document);
        return Json(document.Changes.All.Select((change, index) => new Dictionary<string, object?>
        {
            ["number"] = index + 1,
            ["id"] = change.Id,
            ["kind"] = change.Kind.ToString(),
            ["author"] = change.Author,
            ["date"] = change.Date,
            ["comment"] = change.Comment,
            ["text"] = change is Deletion deletion
                ? string.Join('\n', tree.Paragraphs(deletion.Removed).Select(paragraph => paragraph.Text))
                : spans.GetValueOrDefault(change.Id, string.Empty),
            ["withinInsertion"] = change is Deletion { WithinInsertion: { } within } ? within : null,
        }).ToList());
    }

    public string Fields(IEnumerable<FolioStoryParagraph> paragraphs) => Json(paragraphs
        .SelectMany(paragraph => paragraph.Paragraph.Content.Runs.Select(run => (paragraph.Story, Run: run)))
        .Where(entry => entry.Run.Field != TextFieldKind.None)
        .Select(entry => new Dictionary<string, object?>
        {
            ["story"] = entry.Story,
            ["kind"] = entry.Run.Field.ToString(),
            ["argument"] = entry.Run.FieldArgument,
            ["result"] = entry.Run.Text,
            ["format"] = entry.Run.FieldDetail?.Format,
            ["fixed"] = entry.Run.FieldDetail?.Fixed,
        }).ToList());

    public string Hyperlinks(IEnumerable<ParagraphBlock> paragraphs) => Json(paragraphs
        .SelectMany(paragraph => paragraph.Content.Runs)
        .Where(run => !string.IsNullOrEmpty(run.Hyperlink))
        .Select(run => new Dictionary<string, object?> { ["text"] = run.Text, ["target"] = run.Hyperlink, ["tip"] = run.HyperlinkTip })
        .ToList());

    public string ContentControls(IEnumerable<ParagraphBlock> paragraphs) => Json(paragraphs
        .SelectMany(paragraph => paragraph.Marks.OfType<ContentControlMark>())
        .Where(mark => mark.Edge == MarkEdge.Start)
        .Select(mark => new Dictionary<string, object?>
        {
            ["id"] = mark.ControlId,
            ["kind"] = mark.Control?.Kind.ToString(),
            ["title"] = mark.Control?.Title,
            ["tag"] = mark.Control?.Tag,
            ["contentLocked"] = mark.Control?.ContentLocked,
            ["controlLocked"] = mark.Control?.ControlLocked,
            ["showingPlaceholder"] = mark.Control?.ShowingPlaceholder,
            ["items"] = mark.Control?.Items.Select(item => item.DisplayText).ToList(),
        }).ToList());

    public string PageStyles(TextDocument document)
    {
        return Json(document.Styles.Page.All.Select(style => new Dictionary<string, object?>
        {
            ["name"] = style.Name,
            ["initial"] = style.Name == document.InitialPageStyle,
            ["orientation"] = style.Orientation.ToString(),
            ["widthCm"] = describer.Centimeters(style.Size.Width),
            ["heightCm"] = describer.Centimeters(style.Size.Height),
            ["marginsCm"] = Margins(style.Margins),
            ["columns"] = style.Columns.Count,
            ["columnGapCm"] = describer.Centimeters(style.Columns.Gap),
            ["columnSeparator"] = style.Columns.Separator,
            ["next"] = style.NextStyleName,
            ["header"] = HeaderFooter(style.Header),
            ["footer"] = HeaderFooter(style.Footer),
        }).ToList());
    }

    public string Sections(TextDocument document) => Json(tree.Blocks(document.Body).OfType<SectionBlock>().Select(section => new Dictionary<string, object?>
    {
        ["name"] = section.Name,
        ["columns"] = section.Columns.Count,
        ["columnGapCm"] = describer.Centimeters(section.Columns.Gap),
        ["columnSeparator"] = section.Columns.Separator,
        ["paragraphs"] = tree.Paragraphs(section.Content).Count(),
    }).ToList());

    public string Style(TextDocument document, string family, string name)
    {
        var styles = document.Styles;
        IEnumerable<DocumentStyle> all = (family ?? string.Empty).ToLowerInvariant() switch
        {
            "paragraph" => styles.Paragraph.All,
            "character" => styles.Character.All,
            "list" => styles.List.All,
            "table" => styles.Table.All,
            "page" => styles.Page.All,
            "frame" => styles.Frame.All,
            _ => throw new ArgumentException($"'{family}' is not a style family. Use paragraph, character, list, table, page or frame.", nameof(family)),
        };
        var list = all.ToList();
        if (string.IsNullOrEmpty(name))
            return Json(list.Select(style => new Dictionary<string, object?> { ["name"] = style.Name, ["parent"] = style.ParentName }).ToList());
        var found = list.FirstOrDefault(style => style.Name == name)
            ?? throw new ArgumentException($"There is no {family} style '{name}'. The document has: {string.Join(", ", list.Select(style => style.Name))}.", nameof(name));
        var chain = new List<string>();
        for (var parent = found.ParentName; parent is not null && chain.Count < 32; parent = list.FirstOrDefault(style => style.Name == parent)?.ParentName)
            chain.Add(parent);
        return Json(new Dictionary<string, object?> { ["name"] = found.Name, ["parent"] = found.ParentName, ["inherits"] = chain });
    }

    public string Document(TextDocument document)
    {
        var properties = document.Properties;
        return Json(new Dictionary<string, object?>
        {
            ["title"] = properties.Title,
            ["subject"] = properties.Subject,
            ["description"] = properties.Description,
            ["author"] = properties.Author,
            ["lastModifiedBy"] = properties.LastModifiedBy,
            ["keywords"] = properties.Keywords,
            ["created"] = properties.Created,
            ["modified"] = properties.Modified,
            ["language"] = properties.Language,
            ["custom"] = properties.Custom,
            ["protection"] = document.Protection.Restriction.ToString(),
            ["protectedFields"] = document.Marks.Fields,
            ["protectedBookmarks"] = document.Marks.Bookmarks,
            ["trackChanges"] = document.Changes.IsRecording,
            ["changeTrackingProtected"] = document.Changes.ProtectionKey is not null,
            ["macros"] = document.Macros.All.Select(macro => new Dictionary<string, object?> { ["name"] = macro.Name, ["language"] = macro.Language.ToString() }).ToList(),
            ["commentCount"] = document.Comments.All.Count,
            ["noteCount"] = document.Notes.All.Count,
            ["objectCount"] = document.Objects.All.Count,
        });
    }

    private Dictionary<string, int> ParagraphNumbers(IReadOnlyList<ParagraphBlock> all)
    {
        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < all.Count; index++) numbers[all[index].Id] = index + 1;
        return numbers;
    }

    private Dictionary<string, string> ChangeTexts(TextDocument document)
    {
        var texts = new Dictionary<string, System.Text.StringBuilder>(StringComparer.Ordinal);
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            var starts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var mark in paragraph.Marks.OfType<ChangeMark>())
            {
                if (mark.Edge == MarkEdge.Start) starts[mark.ChangeId] = mark.Offset;
                else
                {
                    var from = starts.GetValueOrDefault(mark.ChangeId, 0);
                    var to = Math.Min(mark.Offset, paragraph.Length);
                    if (to > from) (texts.TryGetValue(mark.ChangeId, out var text) ? text : texts[mark.ChangeId] = new()).Append(paragraph.Text, from, to - from);
                    starts.Remove(mark.ChangeId);
                }
            }
            foreach (var (id, from) in starts)
                if (paragraph.Length > from) (texts.TryGetValue(id, out var text) ? text : texts[id] = new()).Append(paragraph.Text, from, paragraph.Length - from);
        }
        return texts.ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
    }

    private Dictionary<string, object?> ObjectDescription(AnchoredObject item, int number)
    {
        var description = new Dictionary<string, object?>
        {
            ["number"] = number,
            ["id"] = item.Id,
            ["name"] = item.Name,
            ["anchor"] = item.Anchor.GetType().Name.Replace("Anchor", string.Empty, StringComparison.Ordinal),
            ["wrap"] = item.Wrap.ToString(),
            ["xCm"] = describer.Centimeters(item.Placement.X),
            ["yCm"] = describer.Centimeters(item.Placement.Y),
            ["horizontalRelation"] = item.Placement.Horizontal.ToString(),
            ["verticalRelation"] = item.Placement.Vertical.ToString(),
            ["widthCm"] = describer.Centimeters(item.Size.Width),
            ["heightCm"] = describer.Centimeters(item.Size.Height),
            ["rotationDegrees"] = item.RotationDegrees,
            ["inBackground"] = item.InBackground,
            ["style"] = item.StyleName,
        };
        switch (item.Content)
        {
            case EmbeddedContent embedded:
                description["type"] = "object";
                description["content"] = describer.Object(embedded.Value);
                if (embedded.Story is { } story) description["text"] = string.Join('\n', tree.Paragraphs(story).Select(paragraph => paragraph.Text));
                break;
            case TextBoxContent box:
                description["type"] = "textBox";
                description["text"] = string.Join('\n', tree.Paragraphs(box.Content).Select(paragraph => paragraph.Text));
                break;
        }
        return description;
    }

    private Dictionary<string, object?> Settings(NoteSettings settings) => new()
    {
        ["placement"] = settings.Placement.ToString(),
        ["format"] = settings.FormatName,
        ["startAt"] = settings.StartAt,
        ["restart"] = settings.Restart.ToString(),
        ["paragraphStyle"] = settings.ParagraphStyleName,
    };

    private Dictionary<string, object?> Margins(PulseOffice.Foundation.Units.Margins margins) => new()
    {
        ["start"] = describer.Centimeters(margins.Left),
        ["top"] = describer.Centimeters(margins.Top),
        ["end"] = describer.Centimeters(margins.Right),
        ["bottom"] = describer.Centimeters(margins.Bottom),
    };

    private Dictionary<string, object?> HeaderFooter(HeaderFooterContent content) => new()
    {
        ["enabled"] = content.Enabled,
        ["default"] = string.Join('\n', tree.Paragraphs(content.Default).Select(paragraph => paragraph.Text)),
        ["first"] = content.First is { } first ? string.Join('\n', tree.Paragraphs(first).Select(paragraph => paragraph.Text)) : null,
        ["even"] = content.Even is { } even ? string.Join('\n', tree.Paragraphs(even).Select(paragraph => paragraph.Text)) : null,
    };

    private string Json(object value) => JsonSerializer.Serialize(value, _json);
}
