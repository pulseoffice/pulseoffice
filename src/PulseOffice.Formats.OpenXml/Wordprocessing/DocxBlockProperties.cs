using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxBlockCarriers
{
    public ParagraphBlock? First(BlockContainer container) => container.Blocks.FirstOrDefault() switch
    {
        ParagraphBlock paragraph => paragraph,
        SectionBlock { Index: null } section => First(section.Content),
        _ => null,
    };

    public ParagraphBlock? Last(BlockContainer container) => container.Blocks.LastOrDefault() switch
    {
        ParagraphBlock paragraph => paragraph,
        SectionBlock { Index: null } section => Last(section.Content),
        _ => null,
    };

    public bool Carries(SectionBlock section) => First(section.Content) is not null && Last(section.Content) is not null;

    public bool Carries(TableCell cell) => cell.Content.Blocks.FirstOrDefault() is ParagraphBlock;
}

public sealed class DocxBlockProperties(DocxCustomXmlParts parts, DocxListHeaderIndent listHeaders, DocxBlockCarriers carriers)
{
    public const string Namespace = "urn:pulseoffice:block-properties";

    public const string BookmarkPrefix = "_PulseBlock";

    private const int LargestCount = 65536;

    private const int LargestKeyBytes = 4096;

    private readonly XNamespace _bp = Namespace;

    private sealed class Writing(DocxWriteContext context)
    {
        public DocxWriteContext Context { get; } = context;

        public List<XElement> Entries { get; } = [];

        public string Next() => BookmarkPrefix + (Entries.Count + 1).ToString(CultureInfo.InvariantCulture);
    }

    public void Write(MainDocumentPart main, DocxWriteContext context)
    {
        var writing = new Writing(context);
        Visit(context.Document.Body, writing);
        if (writing.Entries.Count == 0) return;
        parts.Add(main, new XElement(_bp + "blocks", new XAttribute(XNamespace.Xmlns + "bp", _bp), writing.Entries));
    }

    public void Read(MainDocumentPart main, DocxReadContext context)
    {
        var document = context.Document;
        var count = 0;
        var carried = new HashSet<SectionBlock>(ReferenceEqualityComparer.Instance);
        foreach (var root in parts.Roots(main, _bp + "blocks"))
            foreach (var entry in root.Elements())
            {
                if (++count > LargestCount) return;
                if (entry.Attribute("bookmark")?.Value is not { Length: > 0 } bookmark || !context.CarrierStarts.TryGetValue(bookmark, out var start)) continue;
                var end = context.CarrierEnds.GetValueOrDefault(bookmark, start);
                if (entry.Name == _bp + "listHeader") ReadListHeader(entry, Find(document.Body, start));
                else if (entry.Name == _bp + "cell") ReadCell(entry, document.Body, start);
                else if (entry.Name == _bp + "table") ReadTable(entry, document.Body, start);
                else if (entry.Name == _bp + "section") ReadSection(entry, document, start, end, carried);
            }
    }

    private void Visit(BlockContainer container, Writing writing)
    {
        foreach (var block in container.Blocks)
        {
            switch (block)
            {
                case ParagraphBlock paragraph when listHeaders.IsHeader(paragraph.Content, writing.Context.Document.Styles):
                    WriteListHeader(paragraph, writing);
                    break;
                case TableBlock table:
                    if ((table.KeepWithNext || !table.AllowSplit || table.RangeLink is not null) && table.Rows.Count > 0 && table.ColumnCount > 0 && carriers.Carries(table.Cell(0, 0)))
                        WriteTable(table, (ParagraphBlock)table.Cell(0, 0).Content.Blocks[0], writing);
                    foreach (var cell in table.Rows.SelectMany(row => row.Cells))
                    {
                        if (cell.NumberFormat is { } format && carriers.Carries(cell)) WriteCell((ParagraphBlock)cell.Content.Blocks[0], format, writing);
                        Visit(cell.Content, writing);
                    }
                    break;
                case SectionBlock { Index: null } section:
                    WriteSection(section, writing);
                    Visit(section.Content, writing);
                    break;
            }
        }
    }

    private void WriteListHeader(ParagraphBlock paragraph, Writing writing)
    {
        var content = paragraph.Content;
        var entry = new XElement(_bp + "listHeader", new XAttribute("level", content.BulletLevel.ToString(CultureInfo.InvariantCulture)));
        if (content.ListStyleName is { } list) entry.Add(new XAttribute("list", list));
        if (content.MarginLeft is { } margin) entry.Add(new XAttribute("margin", margin.ToString("R", CultureInfo.InvariantCulture)));
        Mark(paragraph, paragraph, entry, writing);
    }

    private void WriteCell(ParagraphBlock first, CellNumberFormat format, Writing writing)
    {
        var entry = new XElement(_bp + "cell",
            new XAttribute("kind", format.Kind.ToString()),
            new XAttribute("decimals", format.Decimals.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("grouping", format.Grouping ? "true" : "false"));
        if (format.Symbol is { } symbol) entry.Add(new XAttribute("symbol", symbol));
        if (format.LongDate) entry.Add(new XAttribute("long-date", "true"));
        Mark(first, first, entry, writing);
    }

    private void WriteTable(TableBlock table, ParagraphBlock first, Writing writing)
    {
        var entry = new XElement(_bp + "table");
        if (table.KeepWithNext) entry.Add(new XAttribute("keep-with-next", "true"));
        if (!table.AllowSplit) entry.Add(new XAttribute("split", "false"));
        if (table.RangeLink is { } link)
            entry.Add(new XAttribute("link-source", link.Source), new XAttribute("link-sheet", link.Sheet), new XAttribute("link-range", link.Range),
                link.Refresh.IsAutomatic ? new XAttribute("link-refresh", link.Refresh.Token) : null, link.Digest is { } digest ? new XAttribute("link-digest", digest) : null);
        Mark(first, first, entry, writing);
    }

    private void ReadTable(XElement entry, BlockContainer body, string paragraphId)
    {
        if (TableOf(body, paragraphId) is not { } table) return;
        table.KeepWithNext = (string?)entry.Attribute("keep-with-next") == "true";
        table.AllowSplit = (string?)entry.Attribute("split") != "false";
        if ((string?)entry.Attribute("link-source") is { Length: > 0 } source && (string?)entry.Attribute("link-sheet") is { Length: > 0 } sheet
            && (string?)entry.Attribute("link-range") is { Length: > 0 } range)
            table.RangeLink = new PulseOffice.Document.Embedding.SheetRangeLink(source, sheet, range)
            {
                Refresh = PulseOffice.Document.Embedding.RangeLinkRefresh.Parse((string?)entry.Attribute("link-refresh")),
                Digest = (string?)entry.Attribute("link-digest"),
            };
    }

    private TableBlock? TableOf(BlockContainer container, string paragraphId)
    {
        foreach (var block in container.Blocks)
        {
            switch (block)
            {
                case SectionBlock section when TableOf(section.Content, paragraphId) is { } inSection:
                    return inSection;
                case TableBlock table:
                    if (table.Rows.Count > 0 && table.ColumnCount > 0 && table.Cell(0, 0).Content.Blocks.FirstOrDefault() is ParagraphBlock { } first && first.Id == paragraphId) return table;
                    foreach (var cell in table.Rows.SelectMany(row => row.Cells))
                        if (TableOf(cell.Content, paragraphId) is { } nested) return nested;
                    break;
            }
        }
        return null;
    }

    private void WriteSection(SectionBlock section, Writing writing)
    {
        if (carriers.First(section.Content) is not { } first || carriers.Last(section.Content) is not { } last) return;
        var entry = new XElement(_bp + "section", new XAttribute("name", section.Name));
        if (section.Protected) entry.Add(new XAttribute("protected", "true"));
        if (section.ProtectionKey is { Length: > 0 } key) entry.Add(new XAttribute("key", Convert.ToBase64String(key)));
        if (section.Hidden) entry.Add(new XAttribute("hidden", "true"));
        if (section.CollectsEndnotes is { } collects) entry.Add(new XAttribute("endnotes", collects ? "collect" : "keep"));
        if (section.Condition is { } condition) entry.Add(new XAttribute("condition", condition));
        if (section.LinkedFile is { } link) entry.Add(new XAttribute("link", link));
        if (section.IndentLeft.Value > 0) entry.Add(new XAttribute("indent-left", section.IndentLeft.Value.ToString(CultureInfo.InvariantCulture)));
        if (section.IndentRight.Value > 0) entry.Add(new XAttribute("indent-right", section.IndentRight.Value.ToString(CultureInfo.InvariantCulture)));
        if (section.Background is { } background) entry.Add(new XAttribute("background", background.ToString("X8", CultureInfo.InvariantCulture)));
        Mark(first, last, entry, writing);
    }

    private void Mark(ParagraphBlock first, ParagraphBlock last, XElement entry, Writing writing)
    {
        if (writing.Entries.Count >= LargestCount) return;
        if (!writing.Context.WrittenParagraphs.TryGetValue(first.Id, out var opening) || !writing.Context.WrittenParagraphs.TryGetValue(last.Id, out var closing)) return;
        var name = writing.Next();
        var id = writing.Context.Bookmarks[name].ToString(CultureInfo.InvariantCulture);
        var start = new W.BookmarkStart { Id = id, Name = name };
        if (opening.ParagraphProperties is { } properties) properties.InsertAfterSelf(start);
        else opening.PrependChild(start);
        closing.AppendChild(new W.BookmarkEnd { Id = id });
        entry.SetAttributeValue("bookmark", name);
        writing.Entries.Add(entry);
    }

    private void ReadListHeader(XElement entry, ParagraphBlock? paragraph)
    {
        if (paragraph is null) return;
        paragraph.Content = paragraph.Content with
        {
            ListHeader = true,
            ListSuppressed = false,
            ListStyleName = entry.Attribute("list")?.Value is { Length: > 0 } list ? list : null,
            BulletLevel = int.TryParse(entry.Attribute("level")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var level) ? Math.Clamp(level, 0, 9) : 0,
            MarginLeft = double.TryParse(entry.Attribute("margin")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var margin) && double.IsFinite(margin) ? margin : null,
        };
    }

    private void ReadCell(XElement entry, BlockContainer body, string paragraphId)
    {
        if (Cell(body, paragraphId) is not { } cell || !Enum.TryParse<CellValueKind>(entry.Attribute("kind")?.Value, out var kind) || !Enum.IsDefined(kind)) return;
        var decimals = int.TryParse(entry.Attribute("decimals")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? Math.Clamp(parsed, 0, 20) : 2;
        cell.NumberFormat = new CellNumberFormat(kind, decimals, entry.Attribute("grouping")?.Value != "false")
        {
            Symbol = entry.Attribute("symbol")?.Value,
            LongDate = entry.Attribute("long-date")?.Value == "true",
        };
    }

    private void ReadSection(XElement entry, TextDocument document, string start, string end, HashSet<SectionBlock> carried)
    {
        if (Range(document.Body, start, end) is not { } range) return;
        var (container, first, last) = range;
        SectionBlock section;
        if (container.Owner is { } owner && !carried.Contains(owner) && first == 0 && last == container.Content.Count - 1) section = owner;
        else
        {
            var content = container.Content.Blocks.Skip(first).Take(last - first + 1).ToList();
            container.Content.RemoveRange(first, content.Count);
            var columns = content.Count > 1 && content[0] is SectionBlock { Index: null, Columns.Count: > 1 } wrapped && !carried.Contains(wrapped) ? wrapped : null;
            if (columns is not null)
            {
                var inner = columns.Content.Blocks.ToList();
                columns.Content.RemoveRange(0, inner.Count);
                content = [.. inner, .. content.Skip(1)];
            }
            section = new SectionBlock(document.NextId("s"), string.Empty, new BlockContainer(content));
            if (columns is not null) section.Columns = columns.Columns;
            container.Content.Insert(first, section);
        }
        carried.Add(section);
        if (entry.Attribute("name")?.Value is { Length: > 0 } name) section.Name = name;
        section.Protected = entry.Attribute("protected")?.Value == "true";
        section.ProtectionKey = Key(entry.Attribute("key")?.Value);
        section.Hidden = entry.Attribute("hidden")?.Value == "true";
        section.CollectsEndnotes = entry.Attribute("endnotes")?.Value switch { "collect" => true, "keep" => false, _ => null };
        section.Condition = entry.Attribute("condition")?.Value;
        section.LinkedFile = entry.Attribute("link")?.Value;
        section.IndentLeft = Indent(entry.Attribute("indent-left")?.Value);
        section.IndentRight = Indent(entry.Attribute("indent-right")?.Value);
        section.Background = uint.TryParse(entry.Attribute("background")?.Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var background) ? background : null;
    }

    private PulseOffice.Foundation.Units.Twip Indent(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var twips) && twips is > 0 and < 1440 * 50 ? new(twips) : PulseOffice.Foundation.Units.Twip.Zero;

    private byte[]? Key(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > LargestKeyBytes) return null;
        var bytes = new byte[text.Length];
        return Convert.TryFromBase64String(text, bytes, out var written) && written > 0 ? bytes[..written] : null;
    }

    private sealed record Holder(BlockContainer Content, SectionBlock? Owner);

    private (Holder Container, int First, int Last)? Range(BlockContainer root, string start, string end)
    {
        var pending = new Stack<Holder>();
        pending.Push(new Holder(root, null));
        while (pending.Count > 0)
        {
            var holder = pending.Pop();
            var first = Position(holder.Content, start);
            var last = Position(holder.Content, end);
            if (first >= 0 && last >= first)
            {
                if (first == last && holder.Content[first] is SectionBlock inner && Position(inner.Content, start) >= 0 && Position(inner.Content, end) >= 0)
                {
                    pending.Push(new Holder(inner.Content, inner));
                    continue;
                }
                return (holder, first, last);
            }
            if (first >= 0 && holder.Content[first] is SectionBlock nested) pending.Push(new Holder(nested.Content, nested));
        }
        return null;
    }

    private int Position(BlockContainer container, string paragraphId)
    {
        for (var index = 0; index < container.Count; index++)
            if (Holds(container[index], paragraphId)) return index;
        return -1;
    }

    private bool Holds(Block block, string paragraphId) => block switch
    {
        ParagraphBlock paragraph => paragraph.Id == paragraphId,
        SectionBlock section => section.Content.Blocks.Any(child => Holds(child, paragraphId)),
        _ => false,
    };

    private ParagraphBlock? Find(BlockContainer container, string paragraphId)
    {
        foreach (var block in container.Blocks)
        {
            switch (block)
            {
                case ParagraphBlock paragraph when paragraph.Id == paragraphId:
                    return paragraph;
                case SectionBlock section when Find(section.Content, paragraphId) is { } inSection:
                    return inSection;
                case TableBlock table:
                    foreach (var cell in table.Rows.SelectMany(row => row.Cells))
                        if (Find(cell.Content, paragraphId) is { } inCell) return inCell;
                    break;
            }
        }
        return null;
    }

    private TableCell? Cell(BlockContainer container, string paragraphId)
    {
        foreach (var block in container.Blocks)
        {
            switch (block)
            {
                case SectionBlock section when Cell(section.Content, paragraphId) is { } inSection:
                    return inSection;
                case TableBlock table:
                    foreach (var cell in table.Rows.SelectMany(row => row.Cells))
                    {
                        if (cell.Content.Blocks.FirstOrDefault() is ParagraphBlock { } first && first.Id == paragraphId) return cell;
                        if (Cell(cell.Content, paragraphId) is { } nested) return nested;
                    }
                    break;
            }
        }
        return null;
    }
}
