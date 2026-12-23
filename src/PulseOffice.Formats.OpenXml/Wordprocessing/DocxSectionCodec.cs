using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public sealed class DocxSectionCodec(DocxBlockWriter writer, DocxBlockReader reader, DocxValues values, DocxBorders borders, DocxWatermarks watermarks, DocxHeaderFooterExtent extents, DocxSectionStarts starts, IUnusedHeaderVariants hiddenHeaders, DocxNumberFormats formats, DocxNoteSettingsCodec notes)
{
    private const int DefaultColumnGap = 720;

    public DocxSectionStarts Starts { get; } = starts;

    private const int SmallestPage = 144;
    private const int LargestPage = 158_400;
    private const int LargestColumnCount = SectionColumns.LargestCount;
    private const int LargestStart = 32_767;

    public W.SectionProperties Write(PageStyle style, int? restart, bool continuous, MainDocumentPart main, DocxWriteContext context) =>
        Write(style, restart, continuous, !continuous, null, main, context);

    public W.SectionProperties Write(PageStyle style, int? restart, bool continuous, bool headers, int? lineRestart, MainDocumentPart main, DocxWriteContext context, int? lineStart = null, bool nextColumn = false)
    {
        var section = new W.SectionProperties();
        context.WrittenPageStyles.Add(style.Name);
        if (headers)
        {
            References(style.Header, isHeader: true, style, main, context, section);
            References(style.Footer, isHeader: false, style, main, context, section);
        }
        var inset = style.Borders ?? new PulseOffice.Text.Rich.BoxBorders();
        section.Append(notes.WriteSection(context.Document));
        if (continuous) section.Append(new W.SectionType { Val = nextColumn ? W.SectionMarkValues.NextColumn : W.SectionMarkValues.Continuous });
        else if (Starts.Mark(style, context.Document) is { } mark) section.Append(new W.SectionType { Val = mark });
        section.Append(new W.PageSize
        {
            Width = (uint)style.Width.Value,
            Height = (uint)style.Height.Value,
            Orient = style.Orientation == PageOrientation.Landscape ? W.PageOrientationValues.Landscape : null,
        });
        var headerExtent = extents.Of(context.Document, style.Header);
        var footerExtent = extents.Of(context.Document, style.Footer);
        section.Append(new W.PageMargin
        {
            Top = style.Margins.Top.Value + headerExtent + Twips(inset, PulseOffice.Text.Rich.BorderSide.Top),
            Bottom = style.Margins.Bottom.Value + footerExtent + Twips(inset, PulseOffice.Text.Rich.BorderSide.Bottom),
            Left = (uint)(style.Margins.Left.Value + Twips(inset, PulseOffice.Text.Rich.BorderSide.Left)),
            Right = (uint)(style.Margins.Right.Value + Twips(inset, PulseOffice.Text.Rich.BorderSide.Right)),
            Header = (uint)(style.Header.Enabled ? style.Margins.Top : style.Header.DistanceWhenOff ?? style.Margins.Top).Value,
            Footer = (uint)(style.Footer.Enabled ? style.Margins.Bottom : style.Footer.DistanceWhenOff ?? style.Margins.Bottom).Value,
            Gutter = (uint)Math.Max(0, style.Gutter.Value),
        });
        if (style.Borders is { HasLines: true } box)
            section.Append(borders.Write(new W.PageBorders { OffsetFrom = W.PageBorderOffsetValues.Text }, box));
        if (context.Document.LineNumbering is { } lines)
            section.Append(new W.LineNumberType
            {
                CountBy = (short)Math.Clamp(lines.Increment, 1, 100),
                Distance = values.Twips(lines.Distance),
                Restart = lines.RestartEachPage ? W.LineNumberRestartValues.NewPage : lines.RestartEachSection || lineRestart is not null ? W.LineNumberRestartValues.NewSection : W.LineNumberRestartValues.Continuous,
                Start = (lineRestart ?? lineStart ?? lines.Start) is var first && first > 1 ? new Int16Value((short)Math.Min(first - 1, short.MaxValue)) : null,
            });
        var numbering = new W.PageNumberType();
        if (style.NumberFormat is not (NumberFormat.Arabic or NumberFormat.Bullet) && formats.TryWordPage(style.NumberFormat, out var format)) numbering.Format = format;
        if (restart is { } start) numbering.Start = start;
        if (numbering.HasAttributes) section.Append(numbering);
        var columns = new W.Columns { Space = values.Text(style.Columns.Count <= 1 && style.Columns.Gap.Value == 0 ? DefaultColumnGap : style.Columns.Gap.Value) };
        if (style.Columns.Count > 1)
        {
            columns.ColumnCount = (short)style.Columns.Count;
            columns.Separator = style.Columns.Separator;
            if (style.Columns.Uneven)
            {
                columns.EqualWidth = false;
                columns.Append(ColumnWidths(style));
            }
        }

        section.Append(columns);
        if (style.FirstPageDifferent && headers) section.Append(new W.TitlePage());
        if (style.TextGrid is { Mode: not TextGridMode.None } grid)
            section.Append(new W.DocGrid
            {
                Type = grid.Mode == TextGridMode.Lines ? W.DocGridValues.Lines : grid.SnapToCharacters ? W.DocGridValues.SnapToChars : W.DocGridValues.LinesAndChars,
                LinePitch = (int)Math.Round(grid.Pitch * 20),
                CharacterSpace = grid.Mode == TextGridMode.Lines ? null : (int)Math.Round((grid.CharacterWidth - (context.Document.Styles.DefaultCharacter.FontSize ?? 12)) * 4096),
            });
        else if (style.TextGrid is { Mode: TextGridMode.None, BaseHeight: > 0 } pitchOnly)
            section.Append(new W.DocGrid { LinePitch = (int)Math.Round(pitchOnly.BaseHeight * 20) });
        return section;
    }

    public PageStyle Read(string name, W.SectionProperties section, MainDocumentPart main, DocxReadContext context, out int? restart)
    {
        var style = new PageStyle(name);
        var size = section.GetFirstChild<W.PageSize>();
        var width = new Twip(values.Bounded(size?.Width?.Value ?? 11906, SmallestPage, LargestPage));
        var height = new Twip(values.Bounded(size?.Height?.Value ?? 16838, SmallestPage, LargestPage));
        var landscape = size?.Orient?.Value == W.PageOrientationValues.Landscape;
        style.Orientation = landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
        style.Size = landscape ? new DocumentSize(height, width) : new DocumentSize(width, height);
        style.FirstPageDifferent = section.GetFirstChild<W.TitlePage>() is { } title && values.On(title);
        if (section.GetFirstChild<W.VerticalTextAlignmentOnPage>()?.Val?.Value is { } alignment && alignment != W.VerticalJustificationValues.Top) context.Losses.Add("DOCX152");
        var headers = section.Elements<W.HeaderReference>().ToList();
        var footers = section.Elements<W.FooterReference>().ToList();
        context.Watermark = null;
        Content(style.Header, headers.Select(item => (item.Type?.Value, item.Id?.Value)), main, context, isHeader: true, style.FirstPageDifferent);
        style.Watermark = context.Watermark;
        context.Watermark = null;
        Content(style.Footer, footers.Select(item => (item.Type?.Value, item.Id?.Value)), main, context, isHeader: false, style.FirstPageDifferent);
        var margin = section.GetFirstChild<W.PageMargin>();
        var pageBorders = section.GetFirstChild<W.PageBorders>();
        var box = pageBorders is null ? null : borders.Read(pageBorders);
        if (box is { HasLines: true }) style.Borders = box;
        var fromPage = pageBorders?.OffsetFrom?.Value == W.PageBorderOffsetValues.Page;
        var gutter = values.Bounded(margin?.Gutter?.Value ?? 0, 0, LargestPage);
        var gutterAtTop = main.DocumentSettingsPart?.Settings?.GetFirstChild<W.GutterAtTop>() is { } atTop && values.On(atTop);
        var top = values.Bounded(Math.Abs((long)(margin?.Top?.Value ?? 1440)), 0, LargestPage) - (fromPage ? 0 : Twips(box, PulseOffice.Text.Rich.BorderSide.Top));
        var bottom = values.Bounded(Math.Abs((long)(margin?.Bottom?.Value ?? 1440)), 0, LargestPage) - (fromPage ? 0 : Twips(box, PulseOffice.Text.Rich.BorderSide.Bottom));
        var headerDistance = values.Bounded(margin?.Header?.Value ?? 720, 0, LargestPage);
        var footerDistance = values.Bounded(margin?.Footer?.Value ?? 720, 0, LargestPage);
        if (!style.Header.Enabled && margin?.Header is not null) style.Header.DistanceWhenOff = new Twip(headerDistance);
        if (!style.Footer.Enabled && margin?.Footer is not null) style.Footer.DistanceWhenOff = new Twip(footerDistance);
        if (style.Header.Enabled) ReachBody(style.Header, Math.Abs(top) - headerDistance);
        if (style.Footer.Enabled) ReachBody(style.Footer, Math.Abs(bottom) - footerDistance);
        style.Margins = new Margins(
            new Twip(values.Bounded(margin?.Left?.Value ?? 1440, 0, LargestPage) - (fromPage ? 0 : Twips(box, PulseOffice.Text.Rich.BorderSide.Left))),
            new Twip(style.Header.Enabled ? headerDistance : Math.Abs(top)),
            new Twip(values.Bounded(margin?.Right?.Value ?? 1440, 0, LargestPage) - (fromPage ? 0 : Twips(box, PulseOffice.Text.Rich.BorderSide.Right))),
            new Twip(style.Footer.Enabled ? footerDistance : Math.Abs(bottom)));
        style.Columns = Columns(section) is { Count: > 1 } pageColumns ? pageColumns with { BalancedBeforeSection = true } : Columns(section);
        style.Gutter = new Twip(gutter);
        style.GutterAtTop = gutterAtTop;
        if (LineNumbers(section) is { } lineNumbering) context.Document.LineNumbering = lineNumbering;
        var numbering = section.GetFirstChild<W.PageNumberType>();
        if (numbering?.Format?.Value is { } format)
            style.NumberFormat = formats.Model(format) is { } known and not NumberFormat.Bullet ? known : NumberFormat.Arabic;
        restart = numbering?.Start?.Value is { } start ? values.Bounded(start, 0, LargestStart) : null;
        style.TextGrid = Grid(section.GetFirstChild<W.DocGrid>(), style, context.Document.Styles.DefaultCharacter.FontSize ?? 12);
        return style;
    }

    private PageTextGrid? Grid(W.DocGrid? grid, PageStyle style, double fontSize)
    {
        var mode = grid?.Type?.Value;
        if (grid is null) return null;
        var pitch = (grid.LinePitch?.Value ?? 360) / 20.0;
        if (!double.IsFinite(pitch) || pitch < 1 || pitch > 500) pitch = 18;
        if (mode is null || mode == W.DocGridValues.Default)
            return grid.LinePitch is null ? null : new PageTextGrid { Mode = TextGridMode.None, BaseHeight = pitch };
        var body = (style.Height - style.Margins.Top - style.Margins.Bottom).ToPoints();
        var lines = mode == W.DocGridValues.Lines;
        return new PageTextGrid
        {
            Mode = lines ? TextGridMode.Lines : TextGridMode.LinesAndCharacters,
            BaseHeight = pitch,
            LinesPerPage = Math.Clamp((int)Math.Floor(body / pitch), 1, 999),
            CharacterWidth = lines ? fontSize : Math.Clamp(fontSize + (grid.CharacterSpace?.Value ?? 0) / 4096.0, 1, 500),
            SnapToCharacters = mode == W.DocGridValues.SnapToChars,
            Display = false,
        };
    }

    public LineNumbering? LineNumbers(W.SectionProperties section) =>
        section.GetFirstChild<W.LineNumberType>() is { CountBy: not null } lineNumbers
            ? new LineNumbering(Math.Max(1, (int)lineNumbers.CountBy.Value))
            {
                Distance = values.Points(lineNumbers.Distance?.Value) ?? 0.5 * 72 / 2.54,
                RestartEachPage = (lineNumbers.Restart?.Value ?? W.LineNumberRestartValues.NewPage) == W.LineNumberRestartValues.NewPage,
                RestartEachSection = lineNumbers.Restart?.Value == W.LineNumberRestartValues.NewSection,
                Start = values.Bounded((lineNumbers.Start?.Value ?? 0) + 1L, 1, LargestStart),
            }
            : null;

    public int? LineNumberRestart(W.SectionProperties section) =>
        section.GetFirstChild<W.LineNumberType>() is { CountBy: not null, Restart.Value: var restart } lineNumbers && restart == W.LineNumberRestartValues.NewSection
            ? values.Bounded((lineNumbers.Start?.Value ?? 0) + 1L, 1, LargestStart)
            : null;

    public SectionColumns Columns(W.SectionProperties section)
    {
        var columns = section.GetFirstChild<W.Columns>();
        var count = values.Bounded(columns?.ColumnCount?.Value ?? 1, 1, LargestColumnCount);
        if (count <= 1) return SectionColumns.Single;
        var gap = new Twip(values.Bounded(values.Integer(columns!.Space?.Value) ?? 720, 0, LargestPage));
        var result = new SectionColumns(count, gap) { Separator = columns.Separator?.Value ?? false };
        var spans = (columns.EqualWidth is { } equal ? !equal.Value : columns.Elements<W.Column>().Count() >= count)
            ? columns.Elements<W.Column>().Take(count).Select(column => new ColumnSpan(
                new Twip(values.Bounded(values.Integer(column.Width?.Value) ?? 0, 0, LargestPage)),
                new Twip(values.Bounded(values.Integer(column.Space?.Value) ?? 0, 0, LargestPage)))).ToList()
            : [];
        var uneven = spans.Count == count && spans.Sum(span => span.Width.Value) > 0
            && (spans.Select(span => span.Width).Distinct().Skip(1).Any() || spans.Take(count - 1).Any(span => span.Gap != gap));
        return uneven ? result with { Gap = spans[0].Gap, Spans = spans } : result;
    }

    private IEnumerable<W.Column> ColumnWidths(PageStyle style)
    {
        var spans = style.Columns.Spans;
        var text = Math.Max(spans.Count, style.Width.Value - style.BoundMargins.Left.Value - style.Margins.Right.Value);
        var gaps = spans.Take(spans.Count - 1).Sum(span => (long)span.Gap.Value);
        var room = Math.Max(spans.Count, text - gaps);
        var weights = Math.Max(1L, spans.Sum(span => (long)Math.Max(0, span.Width.Value)));
        return spans.Select((span, index) => new W.Column
        {
            Width = values.Text((int)(room * Math.Max(0, span.Width.Value) / weights)),
            Space = index < spans.Count - 1 ? new StringValue(values.Text(span.Gap.Value)) : null,
        });
    }

    public bool Continuous(W.SectionProperties section) =>
        section.GetFirstChild<W.SectionType>()?.Val?.Value is { } type && (type == W.SectionMarkValues.Continuous || type == W.SectionMarkValues.NextColumn);

    public bool NextColumn(W.SectionProperties section) =>
        section.GetFirstChild<W.SectionType>()?.Val?.Value == W.SectionMarkValues.NextColumn;

    private int Twips(PulseOffice.Text.Rich.BoxBorders? borders, PulseOffice.Text.Rich.BorderSide side) =>
        borders is null ? 0 : Twip.FromPoints(borders.Inset(side)).Value;

    private void ReachBody(HeaderFooterContent content, int bodyOffset)
    {
        content.Spacing = Twip.Zero;
        content.MinimumHeight = new Twip(Math.Max(0, bodyOffset));
    }

    private void References(HeaderFooterContent content, bool isHeader, PageStyle style, MainDocumentPart main, DocxWriteContext context, W.SectionProperties section)
    {
        if (isHeader && style.Watermark is { } mark && !content.Enabled)
        {
            var only = main.AddNewPart<HeaderPart>();
            only.Header = new W.Header(watermarks.Paragraph(mark, style, ++context.Watermarks));
            section.Append(new W.HeaderReference { Type = W.HeaderFooterValues.Default, Id = main.GetIdOfPart(only) });
            context.WrittenRegions.Add((true, W.HeaderFooterValues.Default));
        }
        var variants = Variants(content, style, context.Document);
        foreach (var (type, blocks) in variants)
        {
            context.WrittenRegions.Add((isHeader, type));
            var previous = context.Part;
            if (isHeader)
            {
                var part = main.AddNewPart<HeaderPart>();
                context.Part = part;
                part.Header = new W.Header(writer.Write(blocks, context));
                if (style.Watermark is { } watermark) part.Header.PrependChild(watermarks.Paragraph(watermark, style, ++context.Watermarks));
                section.Append(new W.HeaderReference { Type = type, Id = main.GetIdOfPart(part) });
            }
            else
            {
                var part = main.AddNewPart<FooterPart>();
                context.Part = part;
                part.Footer = new W.Footer(writer.Write(blocks, context));
                section.Append(new W.FooterReference { Type = type, Id = main.GetIdOfPart(part) });
            }

            context.Part = previous;
        }
        Blank(isHeader, variants.Select(variant => variant.Type).Concat(isHeader && style.Watermark is not null && !content.Enabled ? [W.HeaderFooterValues.Default] : []).ToList(), main, context, section);
    }

    private void Blank(bool isHeader, List<W.HeaderFooterValues> written, MainDocumentPart main, DocxWriteContext context, W.SectionProperties section)
    {
        foreach (var (_, type) in context.WrittenRegions.Where(region => region.Header == isHeader && !written.Contains(region.Type)).ToList())
        {
            if (!context.BlankRegionParts.TryGetValue(isHeader, out var id))
            {
                OpenXmlPart part = isHeader ? main.AddNewPart<HeaderPart>() : main.AddNewPart<FooterPart>();
                if (part is HeaderPart header) header.Header = new W.Header(new W.Paragraph());
                else ((FooterPart)part).Footer = new W.Footer(new W.Paragraph());
                context.BlankRegionParts[isHeader] = id = main.GetIdOfPart(part);
            }
            section.Append(isHeader ? new W.HeaderReference { Type = type, Id = id } : new W.FooterReference { Type = type, Id = id });
        }
    }

    private List<(W.HeaderFooterValues Type, BlockContainer Blocks)> Variants(HeaderFooterContent content, PageStyle style, PulseOffice.Documents.TextDocument document)
    {
        var variants = new List<(W.HeaderFooterValues Type, BlockContainer Blocks)>();
        if (content.Enabled) variants.Add((W.HeaderFooterValues.Default, content.Default));
        if (style.FirstPageDifferent)
        {
            if (content.Enabled) variants.Add((W.HeaderFooterValues.First, content.First ?? content.Default));
        }
        else if (content.First is { } hiddenFirst) variants.Add((W.HeaderFooterValues.First, hiddenFirst));
        if (style.EvenPagesDifferent)
        {
            if (content.Enabled && content.Even is { } even) variants.Add((W.HeaderFooterValues.Even, even));
        }
        else if (content.Even is { } hiddenEven && !hiddenHeaders.EvenPagesShownInDocument(document)) variants.Add((W.HeaderFooterValues.Even, hiddenEven));
        return variants;
    }

    private void Content(HeaderFooterContent content, IEnumerable<(W.HeaderFooterValues? Type, string? Id)> references, MainDocumentPart main, DocxReadContext context, bool isHeader, bool first)
    {
        foreach (var (type, id) in references)
        {
            if (id is null || main.TryGetPartById(id, out var part) is false || part is null) continue;
            OpenXmlElement? root = isHeader ? (part as HeaderPart)?.Header : (part as FooterPart)?.Footer;
            if (root is null) continue;
            if (isHeader)
            {
                root = (OpenXmlElement)root.CloneNode(true);
                if (watermarks.Extract(root) is { } watermark) context.Watermark ??= watermark;
                if (!root.ChildElements.Any(child => child is W.Paragraph or W.Table or W.SdtBlock)) continue;
            }
            if (root.ChildElements is [W.Paragraph { HasChildren: false }]) continue;
            var previous = context.Part;
            context.Part = part;
            var blocks = reader.Read(root.ChildElements, context);
            context.Part = previous;
            if (type != W.HeaderFooterValues.Even && (type != W.HeaderFooterValues.First || first)) content.Enabled = true;
            if (type == W.HeaderFooterValues.First) content.First = new BlockContainer(blocks);
            else if (type == W.HeaderFooterValues.Even) content.Even = new BlockContainer(blocks);
            else content.Default.Replace(blocks);
        }
        if (first && content.Enabled && content.First is null)
            content.First = new BlockContainer([new ParagraphBlock(context.Document.NextId("p"), string.Empty, isHeader ? DefaultStyleNames.Header : DefaultStyleNames.Footer)]);
    }
}
