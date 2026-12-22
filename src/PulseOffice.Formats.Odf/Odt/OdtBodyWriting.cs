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

internal interface IOdtBlockWriter
{
    void Write(XElement container, IEnumerable<Block> blocks, OdtStyleSink sink, OdtWriteSession session);
}

internal sealed class OdtBlockWriter(
    OdtParagraphWriter paragraphs,
    OdtTableWriter tables,
    OdtSectionWriter sections,
    IStyleResolver resolver,
    OdtStyleNames names,
    OdfRangeLinkCodec rangeLinks) : OdtXml, IOdtBlockWriter
{
    public void Write(XElement container, IEnumerable<Block> blocks, OdtStyleSink sink, OdtWriteSession session)
    {
        XElement? list = null;
        string? listStyle = null;
        string? listThread = null;

        foreach (var block in blocks)
        {
            if (block is ParagraphBlock paragraph && ListStyleOf(paragraph, session) is { } style)
            {
                if (list is null || listStyle != style || listThread != paragraph.Content.ListId)
                {
                    list = new XElement(Text + "list", new XAttribute(Text + "style-name", names.Encode(style)));
                    session.Lists.Write(list, style, paragraph.Content.ListId);
                    listStyle = style;
                    listThread = paragraph.Content.ListId;
                    container.Add(list);
                }
                list.Add(Entry(paragraphs.Write(paragraph, sink, session, this), paragraph.Content));
                continue;
            }

            list = null;
            listStyle = null;
            listThread = null;
            container.Add(block switch
            {
                ParagraphBlock p => paragraphs.Write(p, sink, session, this),
                TableBlock { RangeLink: { } link } t => new XElement(Text + "section",
                    new XAttribute(Text + "name", "RangeLink_" + t.Id),
                    rangeLinks.DdeSource(link, "RangeLink_" + t.Id),
                    tables.Write(t, sink, session, this)),
                TableBlock t => tables.Write(t, sink, session, this),
                SectionBlock s => sections.Write(s, sink, session, this),
                _ => null,
            });
        }
    }

    private string? ListStyleOf(ParagraphBlock paragraph, OdtWriteSession session)
    {
        var content = paragraph.Content;
        if (content.ListSuppressed || (!content.IsListItem && !content.ListHeader && content.ListStyleName is null)) return null;
        return content.ListStyleName ?? resolver.ResolveParagraphStyle(session.Document.Styles, content.StyleName).ListStyleName ?? DefaultStyleNames.List1;
    }

    private XElement Entry(XElement paragraph, TextParagraph model)
    {
        var item = new XElement(Text + (model.ListHeader ? "list-header" : "list-item"), paragraph);
        if (model.ListRestart is { } start && !model.ListHeader) item.Add(new XAttribute(Text + "start-value", start));
        for (var level = Math.Clamp(model.BulletLevel, 0, 9); level > 0; level--)
            item = new XElement(Text + "list-item", new XElement(Text + "list", item));
        return item;
    }
}

internal sealed class OdtParagraphWriter(
    OdtParagraphCodec codec,
    IDirectFormatting direct,
    IStyleResolver resolver,
    OdtStyleNames names,
    OdtInlineWriter inline) : OdtXml
{
    public XElement Write(ParagraphBlock block, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var content = block.Content;
        var properties = direct.Paragraph(content);
        var resolved = resolver.ResolveParagraphStyle(session.Document.Styles, content.StyleName);
        var outline = content.OutlineLevel ?? resolved.OutlineLevel;

        var implied = session.ImpliedInitialPage;
        session.ImpliedInitialPage = null;
        var master = properties.PageStyleName ?? implied;

        var impliedStart = session.ImpliedLineNumberStart;
        session.ImpliedLineNumberStart = null;
        var impliedLineNumber = content.LineNumberRestart is null
            ? impliedStart ?? (session.Document.LineNumbering is { RestartEachSection: true } numbering && properties.PageStyleName is not null ? (int?)numbering.Start : null)
            : null;
        var lineNumber = content.LineNumberRestart ?? impliedLineNumber;

        var paragraphElement = codec.Paragraph(properties, session);
        if (lineNumber is { } restart)
        {
            paragraphElement ??= new XElement(Style + "paragraph-properties");
            paragraphElement.Add(new XAttribute(Text + "line-number", restart));
        }
        var textProperties = codec.Hyphenation(properties).Concat(inline.MarkAttributes(block, session)).ToList();
        var parent = content.StyleName is null ? null : names.Encode(content.StyleName);
        string? styleName = parent;
        if (paragraphElement is not null || textProperties.Count > 0 || master is not null || content.ListSuppressed)
        {
            styleName = sink.Register("paragraph", parent,
            [
                content.ListSuppressed ? new XAttribute(Style + "list-style-name", string.Empty) : null,
                master is null ? null : new XAttribute(Style + "master-page-name", names.Encode(master)),
                implied is not null && properties.PageStyleName is null ? new XAttribute(Pt + "implied-page", "true") : null,
                impliedLineNumber is not null ? new XAttribute(Pt + "implied-line-number", "true") : null,
                paragraphElement,
                textProperties.Count > 0 ? new XElement(Style + "text-properties", textProperties) : null,
            ], "P");
        }

        var element = new XElement(Text + (outline is null ? "p" : "h"));
        if (styleName is not null) element.Add(new XAttribute(Text + "style-name", styleName));
        if (outline is { } level) element.Add(new XAttribute(Text + "outline-level", level));
        if (content.OutlineLevel is null && outline is not null) element.Add(new XAttribute(Pt + "outline-inherited", "true"));
        element.Add(new XAttribute(Xml + "id", block.Id));
        if (content.NextPageStyleName is { } deferred && properties.PageStyleName is null) element.Add(new XAttribute(Pt + "next-master-page", names.Encode(deferred)));
        if (content.IsListItem) element.Add(new XAttribute(Pt + "list-kind", content.Numbered ? "number" : "bullet"));
        if (content.ListStyleName is null && (content.IsListItem || content.BulletLevel > 0))
            element.Add(new XAttribute(Pt + "list-inherited", "true"));

        inline.Write(element, block, sink, session, blocks);
        return element;
    }
}
