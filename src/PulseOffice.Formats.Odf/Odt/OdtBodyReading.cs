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

internal sealed class OdtItemStart(int? value)
{
    private int? _value = value;
    private bool _numbered = true;

    public int? Take()
    {
        var taken = _value;
        _value = null;
        return taken;
    }

    public bool TakeNumber()
    {
        var numbered = _numbered;
        _numbered = false;
        return numbered;
    }
}

internal sealed record OdtListState(string? StyleName, int Depth, bool Header, OdtItemStart Start, string Thread);

internal sealed class OdtStyleLookup(OdtCharacterCodec characters, OdtParagraphCodec paragraphs) : OdtXml
{
    public AutomaticParagraph Paragraph(string? name, OdtReadContext context)
    {
        if (context.Automatic.Find("paragraph", name) is not { } style)
            return new AutomaticParagraph(name is null ? null : context.StyleNames.Resolve(name), ParagraphProperties.None, CharacterProperties.None, null, false);

        var text = style.Element(Style + "text-properties");
        var paragraph = paragraphs.Read(style.Element(Style + "paragraph-properties"), text, context.Drawings);
        var character = characters.Read(text, context.FontFaces).Properties;
        var parent = (string?)style.Attribute(Style + "parent-style-name") is { } p ? context.StyleNames.Resolve(p) : null;
        var master = (string?)style.Attribute(Style + "master-page-name") is { Length: > 0 } m ? context.PageNames.Resolve(m) : null;
        var lineNumber = (string?)style.Element(Style + "paragraph-properties")?.Attribute(Text + "line-number") is { } restart
                         && int.TryParse(restart, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 1
            ? Math.Min(value, 32_767)
            : (int?)null;
        return new AutomaticParagraph(parent, paragraph, character, master, (string?)style.Attribute(Pt + "implied-page") == "true",
            lineNumber, (string?)style.Attribute(Pt + "implied-line-number") == "true", (string?)style.Attribute(Style + "list-style-name") is { Length: 0 });
    }

    public AutomaticText TextStyle(string? name, OdtReadContext context)
    {
        if (context.Automatic.Find("text", name) is not { } style)
            return new AutomaticText(name is null ? null : context.StyleNames.Resolve(name), CharacterProperties.None);

        var parent = (string?)style.Attribute(Style + "parent-style-name") is { } p ? context.StyleNames.Resolve(p) : null;
        return new AutomaticText(parent, characters.Read(style.Element(Style + "text-properties"), context.FontFaces).Properties);
    }
}

internal sealed class OdtBlockReader(OdtParagraphReader paragraphs, OdtTableReader tables, OdtSectionReader sections, OdtObjectReader objects, OdfRangeLinkCodec rangeLinks) : OdtXml
{
    public List<Block> Read(XElement container, OdtReadContext context)
    {
        var blocks = new List<Block>();
        foreach (var child in container.Elements()) Read(child, context, null, blocks);
        return blocks;
    }

    public void Read(XElement element, OdtReadContext context, OdtListState? list, List<Block> blocks)
    {
        if (context.Depth > OdtReadContext.MaximumDepth) return;
        context.Depth++;
        try
        {
            ReadElement(element, context, list, blocks);
        }
        finally
        {
            context.Depth--;
        }
    }

    private void ReadElement(XElement element, OdtReadContext context, OdtListState? list, List<Block> blocks)
    {
        var name = element.Name;
        if (name == Text + "p" || name == Text + "h")
        {
            blocks.Add(paragraphs.Read(element, context, list, this));
        }
        else if (name == Text + "list")
        {
            var style = (string?)element.Attribute(Text + "style-name") ?? list?.StyleName;
            var depth = list is null ? 0 : list.Depth + 1;
            var declared = (string?)element.Attribute(Xml + "id");
            OdtListThread thread;
            if (list is null)
            {
                thread = context.Lists.Read(style, declared, (string?)element.Attribute(Text + "continue-numbering") == "true", (string?)element.Attribute(Text + "continue-list"));
            }
            else
            {
                thread = new OdtListThread(list.Thread, false);
                context.Lists.Declare(declared, list.Thread);
            }
            var restarts = thread.Restarts;
            foreach (var item in element.Elements())
            {
                if (item.Name != Text + "list-item" && item.Name != Text + "list-header") continue;
                int? start = int.TryParse((string?)item.Attribute(Text + "start-value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value, 0, ushort.MaxValue) : null;
                if (restarts && item.Name == Text + "list-item")
                {
                    start ??= context.Document.Styles.List.Find(context.StyleNames.Resolve(style!))?.Level(0).StartAt ?? 1;
                    restarts = false;
                }
                var state = new OdtListState(style, depth, item.Name == Text + "list-header", new OdtItemStart(start), thread.Raw);
                foreach (var child in item.Elements()) Read(child, context, state, blocks);
            }
        }
        else if (name == Table + "table")
        {
            blocks.Add(tables.Read(element, context, this));
        }
        else if (name == Text + "section" && rangeLinks.FromDde(element.Element(Office + "dde-source")) is { } link
            && element.Elements().Where(child => child.Name != Office + "dde-source").ToList() is [{ } only] && only.Name == Table + "table"
            && tables.Read(only, context, this) is TableBlock linked)
        {
            linked.RangeLink = link;
            blocks.Add(linked);
        }
        else if (name == Text + "section" && list is null && (string?)element.Attribute(Pt + "page-columns") is { Length: > 0 } pageStyle
            && context.Document.Styles.Page.Find(pageStyle) is { } page)
        {
            page.Columns = sections.PageColumns(element, context);
            foreach (var child in element.Elements()) Read(child, context, null, blocks);
        }
        else if (name == Text + "section")
        {
            blocks.Add(sections.Read(element, context, this));
        }
        else if (sections.HandlesIndex(name))
        {
            blocks.Add(sections.ReadIndex(element, context, this));
        }
        else if (name == Text + "index-body" || name == Text + "index-title" || IsIndex(name))
        {
            foreach (var child in element.Elements()) Read(child, context, list, blocks);
        }
        else if (objects.Handles(element))
        {
            objects.ReadTopLevel(element, context, this);
        }
    }

    private bool IsIndex(XName name) =>
        name.Namespace == Text && (name.LocalName.EndsWith("-index", StringComparison.Ordinal) || name.LocalName == "table-of-content" || name.LocalName == "bibliography");
}

internal sealed class OdtParagraphReader(
    OdtStyleLookup styles,
    OdtInlineReader inline,
    IDirectFormatting direct,
    IStyleResolver resolver) : OdtXml
{
    public ParagraphBlock Read(XElement element, OdtReadContext context, OdtListState? list, OdtBlockReader blocks)
    {
        var id = context.Id(element, "p");
        var automatic = styles.Paragraph((string?)element.Attribute(Text + "style-name"), context);
        var (runs, marks) = inline.Read(element, id, automatic.Character, context, blocks);
        if (runs.Count == 0 && automatic.Character != CharacterProperties.None) runs = [direct.Set(new TextRun(string.Empty), automatic.Character)];
        var text = string.Concat(runs.Select(run => run.Text));

        var properties = automatic.Paragraph with { PageStyleName = automatic.Implied ? null : automatic.Master };
        var paragraph = direct.Set(new TextParagraph(text) { StyleName = automatic.Parent }, properties).WithRuns(runs);
        if (runs.Count == 0) paragraph = paragraph with { Runs = [] };
        if (automatic.LineNumber is { } lineNumber)
        {
            if (!automatic.LineNumberImplied) paragraph = paragraph with { LineNumberRestart = lineNumber };
            else if (paragraph.PageStyleName is null && context.Document.LineNumbering is { Start: 1 } numbering)
                context.Document.LineNumbering = numbering with { Start = lineNumber };
        }
        if ((string?)element.Attribute(Pt + "next-master-page") is { Length: > 0 } deferred && paragraph.PageStyleName is null)
            paragraph = paragraph with { NextPageStyleName = context.PageNames.Resolve(deferred) };

        var resolved = resolver.ResolveParagraphStyle(context.Document.Styles, paragraph.StyleName);
        if (element.Name == Text + "h" && (string?)element.Attribute(Pt + "outline-inherited") != "true")
        {
            var level = int.TryParse((string?)element.Attribute(Text + "outline-level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 1;
            if (context.Ours || level != resolved.OutlineLevel) paragraph = paragraph with { OutlineLevel = level };
        }

        if (list is null && automatic.ListSuppressed && resolved.ListStyleName is not null)
            paragraph = paragraph with { ListSuppressed = true };

        if (list is not null)
        {
            var listStyle = list.StyleName is null ? null : context.StyleNames.Resolve(list.StyleName);
            var inherited = context.Ours
                ? (string?)element.Attribute(Pt + "list-inherited") == "true"
                : listStyle is not null && listStyle == resolved.ListStyleName;
            var kind = (string?)element.Attribute(Pt + "list-kind");
            var numbered = kind is null
                ? context.Document.Styles.List.Find(listStyle ?? resolved.ListStyleName)?.Level(list.Depth).Format is not (null or NumberFormat.Bullet)
                : kind == "number";
            var header = list.Header || !list.Start.TakeNumber();
            paragraph = paragraph with
            {
                ListStyleName = inherited ? null : listStyle,
                BulletLevel = Math.Min(list.Depth, ListStyle.LevelCount - 1),
                Bullet = !header && !numbered,
                Numbered = !header && numbered,
                ListRestart = list.Start.Take(),
                ListId = list.Thread,
                ListHeader = header,
            };
        }

        return new ParagraphBlock(id, paragraph) { Marks = marks };
    }
}
