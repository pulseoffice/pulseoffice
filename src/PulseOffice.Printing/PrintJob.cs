using System.Globalization;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Printing;

public enum PageSubset
{
    All,
    Odd,
    Even,
}

public enum SheetOrder
{
    AcrossThenDown,
    DownThenAcross,
}

public enum DuplexMode
{
    None,
    LongEdge,
    ShortEdge,
}

public enum SheetOrientation
{
    Automatic,
    Portrait,
    Landscape,
}

public sealed record PrintJobOptions
{
    public DocumentSize? Paper { get; init; }

    public SheetOrientation Orientation { get; init; } = SheetOrientation.Automatic;

    public DuplexMode EffectiveDuplex => Brochure ? DuplexMode.ShortEdge : Duplex;

    public string? PageRange { get; init; }

    public PageSubset Subset { get; init; } = PageSubset.All;

    public bool Reverse { get; init; }

    public int Copies { get; init; } = 1;

    public bool Collate { get; init; } = true;

    public int PagesPerSheet { get; init; } = 1;

    public SheetOrder Order { get; init; } = SheetOrder.AcrossThenDown;

    public bool SheetBorders { get; init; }

    public bool Brochure { get; init; }

    public DuplexMode Duplex { get; init; } = DuplexMode.None;

    public bool Graphics { get; init; } = true;

    public bool BlackText { get; init; }

    public bool Comments { get; init; }
}

public interface IPageRangeParser
{
    IReadOnlyList<int>? Parse(string? range, int pageCount);
}

public sealed class PageRangeParser : IPageRangeParser
{
    public IReadOnlyList<int>? Parse(string? range, int pageCount)
    {
        if (string.IsNullOrWhiteSpace(range)) return [.. Enumerable.Range(0, Math.Max(0, pageCount))];
        var pages = new List<int>();
        foreach (var raw in range.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var dash = raw.IndexOfAny(['-', '–']);
            if (dash < 0)
            {
                if (!Number(raw, out var single)) return null;
                if (single >= 1 && single <= pageCount) pages.Add(single - 1);
                continue;
            }
            var left = raw[..dash].Trim();
            var right = raw[(dash + 1)..].Trim();
            var from = 1;
            var to = pageCount;
            if (left.Length > 0 && !Number(left, out from)) return null;
            if (right.Length > 0 && !Number(right, out to)) return null;
            from = Math.Clamp(from, 0, pageCount + 1);
            to = Math.Clamp(to, 0, pageCount + 1);
            var step = from <= to ? 1 : -1;
            for (var page = from; page != to + step; page += step)
                if (page >= 1 && page <= pageCount) pages.Add(page - 1);
        }
        return pages;
    }

    private bool Number(string text, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}

public interface IPrintImposition
{
    IPrintableDocument Impose(IPrintableDocument document, PrintJobOptions options, bool nativeCopies);

    IReadOnlyList<int> SelectedPages(IPrintableDocument document, PrintJobOptions options);
}

public sealed record SheetSlot(int Page, DocumentRect Area, double Scale, DocumentPoint Offset);

public sealed class PrintImposition(IPageRangeParser ranges) : IPrintImposition
{
    private static readonly int[] Grids = [1, 2, 4, 6, 9, 16];

    private const int MaximumCopies = 999;

    public IReadOnlyList<int> SelectedPages(IPrintableDocument document, PrintJobOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        var pages = ranges.Parse(options.PageRange, document.PageCount) ?? [.. Enumerable.Range(0, document.PageCount)];
        var filtered = options.Subset switch
        {
            PageSubset.Odd => pages.Where(page => page % 2 == 0),
            PageSubset.Even => pages.Where(page => page % 2 == 1),
            _ => pages,
        };
        return [.. filtered];
    }

    public IPrintableDocument Impose(IPrintableDocument document, PrintJobOptions options, bool nativeCopies)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        var source = options.Graphics && !options.BlackText ? document : new FilteredPrintDocument(document, options.Graphics, options.BlackText);
        var pages = SelectedPages(document, options).ToList();
        var page = pages.Count > 0 ? document.PageSize(pages[0]) : new DocumentSize(document.Setup.PageWidth, document.Setup.PageHeight);
        var paper = options.Paper ?? page;
        List<IReadOnlyList<SheetSlot>> sheets;
        DocumentSize sheet;
        if (options.Brochure)
        {
            sheet = Landscape(paper);
            sheets = Brochure(pages, document, sheet);
        }
        else
        {
            var count = Grids.Contains(options.PagesPerSheet) ? options.PagesPerSheet : 1;
            (sheet, var columns, var rows) = Layout(page, paper, count, options.Orientation, options.Paper is not null);
            var fitted = count > 1 || options.Paper is not null || options.Orientation != SheetOrientation.Automatic;
            sheets = [.. pages.Chunk(count).Select(chunk => Grid(chunk, document, sheet, columns, rows, options.Order, fitted))];
        }
        var copies = Math.Clamp(options.Copies, 1, MaximumCopies);
        var repeated = copies > 1 && !nativeCopies;
        if (options.Reverse || repeated) sheets = Arranged(sheets, options, repeated ? copies : 1);
        return new ImposedDocument(source, sheets, sheet, options.SheetBorders && (options.Brochure || options.PagesPerSheet > 1));
    }

    private List<IReadOnlyList<SheetSlot>> Arranged(List<IReadOnlyList<SheetSlot>> sides, PrintJobOptions options, int copies)
    {
        var perPaper = options.EffectiveDuplex == DuplexMode.None ? 1 : 2;
        var papers = sides.Chunk(perPaper).ToList();
        if (options.Reverse) papers.Reverse();
        var copied = options.Collate
            ? Enumerable.Repeat(papers, copies).SelectMany(sequence => sequence)
            : papers.SelectMany(paper => Enumerable.Repeat(paper, copies));
        var arranged = copied.SelectMany(paper => paper.Length == perPaper ? paper : [.. paper, []]).ToList();
        while (arranged.Count > 0 && arranged[^1].Count == 0) arranged.RemoveAt(arranged.Count - 1);
        return arranged;
    }

    private List<IReadOnlyList<SheetSlot>> Brochure(List<int> pages, IPrintableDocument document, DocumentSize sheet)
    {
        var padded = (pages.Count + 3) / 4 * 4;
        var half = new DocumentSize(new Twip(sheet.Width.Value / 2), sheet.Height);
        var sides = new List<IReadOnlyList<SheetSlot>>();
        for (var side = 0; side < padded / 2; side++)
        {
            var (left, right) = side % 2 == 0 ? (padded - 1 - side, side) : (side, padded - 1 - side);
            sides.Add([Fit(left < pages.Count ? pages[left] : -1, document, 0, 0, half.Width.Value, half.Height.Value, 1),
                Fit(right < pages.Count ? pages[right] : -1, document, half.Width.Value, 0, half.Width.Value, half.Height.Value, 1)]);
        }
        return sides;
    }

    private SheetSlot Fit(int source, IPrintableDocument document, int left, int top, int cellWidth, int cellHeight, double gap)
    {
        var page = source >= 0 && source < document.PageCount ? document.PageSize(source) : new DocumentSize(document.Setup.PageWidth, document.Setup.PageHeight);
        var scale = Math.Min(cellWidth / (double)Math.Max(1, page.Width.Value), cellHeight / (double)Math.Max(1, page.Height.Value)) * gap;
        var width = (int)(page.Width.Value * scale);
        var height = (int)(page.Height.Value * scale);
        var x = left + (cellWidth - width) / 2;
        var y = top + (cellHeight - height) / 2;
        return new SheetSlot(source, new DocumentRect(new Twip(x), new Twip(y), new Twip(width), new Twip(height)), scale, new DocumentPoint(new Twip(x), new Twip(y)));
    }

    private (DocumentSize Sheet, int Columns, int Rows) Layout(DocumentSize page, DocumentSize paper, int count, SheetOrientation orientation, bool paperChosen)
    {
        DocumentSize[] candidates = orientation switch
        {
            SheetOrientation.Portrait => [Portrait(paper)],
            SheetOrientation.Landscape => [Landscape(paper)],
            _ when count == 1 => [paperChosen ? (page.Width.Value > page.Height.Value ? Landscape(paper) : Portrait(paper)) : paper],
            _ => [paper, Landscape(paper), Portrait(paper)],
        };
        var best = (Sheet: candidates[0], Columns: 1, Rows: count, Scale: 0.0);
        foreach (var sheet in candidates)
            for (var columns = 1; columns <= count; columns++)
            {
                if (count % columns != 0) continue;
                var rows = count / columns;
                var scale = Math.Min(sheet.Width.Value / (double)columns / page.Width.Value, sheet.Height.Value / (double)rows / page.Height.Value);
                if (scale > best.Scale + 1e-9) best = (sheet, columns, rows, scale);
            }
        return (best.Sheet, best.Columns, best.Rows);
    }

    private IReadOnlyList<SheetSlot> Grid(int[] chunk, IPrintableDocument document, DocumentSize sheet, int columns, int rows, SheetOrder order, bool fitted)
    {
        if (!fitted) return [new SheetSlot(chunk[0], new DocumentRect(Twip.Zero, Twip.Zero, sheet.Width, sheet.Height), 1, new DocumentPoint(Twip.Zero, Twip.Zero))];
        var cellWidth = sheet.Width.Value / columns;
        var cellHeight = sheet.Height.Value / rows;
        var gap = columns * rows == 1 ? 1 : 0.94;
        var slots = new List<SheetSlot>();
        for (var index = 0; index < chunk.Length; index++)
        {
            var (column, row) = order == SheetOrder.AcrossThenDown ? (index % columns, index / columns) : (index / rows, index % rows);
            slots.Add(Fit(chunk[index], document, column * cellWidth, row * cellHeight, cellWidth, cellHeight, gap));
        }
        return slots;
    }

    private DocumentSize Landscape(DocumentSize page) =>
        page.Width.Value >= page.Height.Value ? page : new DocumentSize(page.Height, page.Width);

    private DocumentSize Portrait(DocumentSize page) =>
        page.Width.Value <= page.Height.Value ? page : new DocumentSize(page.Height, page.Width);
}

public sealed class ImposedDocument : IPrintableDocument
{
    private readonly IPrintableDocument _source;
    private readonly IReadOnlyList<IReadOnlyList<SheetSlot>> _sheets;
    private readonly bool _borders;

    public ImposedDocument(IPrintableDocument source, IReadOnlyList<IReadOnlyList<SheetSlot>> sheets, DocumentSize sheet, bool borders)
    {
        _source = source;
        _sheets = sheets;
        _borders = borders;
        Setup = new PageSetup
        {
            Paper = new PaperSize("sheet", sheet),
            Margins = Margins.Zero,
            HeaderHeight = Twip.Zero,
            FooterHeight = Twip.Zero,
        };
    }

    public PageSetup Setup { get; }

    public int PageCount => _sheets.Count;

    public DocumentSize PageSize(int index) =>
        index > 0 && index < _sheets.Count && _sheets[index].Count == 0 ? PageSize(index - 1)
        : index >= 0 && index < _sheets.Count && _sheets[index] is [{ Page: >= 0, Scale: 1 } single] && single.Page < _source.PageCount
            && single.Offset.X == Twip.Zero && single.Offset.Y == Twip.Zero
            ? _source.PageSize(single.Page)
            : new DocumentSize(Setup.PageWidth, Setup.PageHeight);

    public IReadOnlyList<IReadOnlyList<SheetSlot>> Sheets => _sheets;

    public void PaintPage(int index, IPageCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (index < 0 || index >= _sheets.Count) return;
        foreach (var slot in _sheets[index])
        {
            if (slot.Page >= 0 && slot.Page < _source.PageCount)
            {
                if (slot.Scale == 1 && slot.Offset.X == Twip.Zero && slot.Offset.Y == Twip.Zero) _source.PaintPage(slot.Page, canvas);
                else
                {
                    var scaled = new ScaledPageCanvas(canvas, slot.Scale, new DocumentPoint(Twip.Zero, Twip.Zero), slot.Offset);
                    var size = _source.PageSize(slot.Page);
                    _source.PaintPage(slot.Page, new ClippedPageCanvas(scaled, new DocumentRect(Twip.Zero, Twip.Zero, size.Width, size.Height)));
                }
            }
            if (_borders) Frame(canvas, slot.Area);
        }
    }

    private void Frame(IPageCanvas canvas, DocumentRect area)
    {
        var thin = Twip.FromPoints(0.5);
        var color = new PrintColor(120, 120, 120);
        canvas.DrawLine(new DocumentPoint(area.Left, area.Top), new DocumentPoint(area.Right, area.Top), color, thin);
        canvas.DrawLine(new DocumentPoint(area.Right, area.Top), new DocumentPoint(area.Right, area.Bottom), color, thin);
        canvas.DrawLine(new DocumentPoint(area.Right, area.Bottom), new DocumentPoint(area.Left, area.Bottom), color, thin);
        canvas.DrawLine(new DocumentPoint(area.Left, area.Bottom), new DocumentPoint(area.Left, area.Top), color, thin);
    }
}

public sealed class FilteredPrintDocument(IPrintableDocument source, bool graphics, bool blackText) : IPrintableDocument
{
    public PageSetup Setup => source.Setup;

    public int PageCount => source.PageCount;

    public DocumentSize PageSize(int index) => source.PageSize(index);

    public PrintPageLabel? PageLabel(int index) => source.PageLabel(index);

    public void PaintPage(int index, IPageCanvas canvas) => source.PaintPage(index, new FilteredPageCanvas(canvas, graphics, blackText));
}

public sealed class FilteredPageCanvas(IPageCanvas inner, bool graphics, bool blackText) : IPageCanvas
{
    public DocumentSize PageSize => inner.PageSize;

    public Twip MeasureText(string text, PrintFont font) => inner.MeasureText(text, font);

    public void FillRectangle(DocumentRect rect, PrintColor color) => inner.FillRectangle(rect, color);

    public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) => inner.DrawLine(from, to, color, thickness);

    public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) =>
        inner.DrawText(text, bounds, font, blackText ? PrintColor.Black : color, alignment, baseline);

    public void DrawPath(PrintPath path)
    {
        if (graphics) inner.DrawPath(path);
    }

    public void DrawImage(PageImage image, DocumentRect bounds)
    {
        if (graphics) inner.DrawImage(image, bounds);
    }

    public void DrawGlyphs(PrintGlyphRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        inner.DrawGlyphs(blackText ? run with { Color = PrintColor.Black } : run);
    }

    public IDisposable Clip(DocumentRect area) => inner.Clip(area);

    public void Tag(PrintTag? tag) => inner.Tag(tag);

    public void BeginArtifact() => inner.BeginArtifact();

    public void EndArtifact() => inner.EndArtifact();

    public void MarkHeading(int level, string title, double topPoints) => inner.MarkHeading(level, title, topPoints);

    public void MarkTarget(string name, double topPoints) => inner.MarkTarget(name, topPoints);

    public void MarkLink(DocumentRect area, string target) => inner.MarkLink(area, target);

    public void MarkNote(DocumentRect area, PrintNote note) => inner.MarkNote(area, note);

    public void MarkField(DocumentRect area, PrintFormField field) => inner.MarkField(area, field);
}
