using PulseOffice.Drawing.Printing;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.Printing;

public readonly record struct SheetPage(BandSlice Columns, BandSlice Rows, int Number);

public sealed class SheetPrintDocument : IPrintableDocument
{
    private readonly Worksheet _sheet;
    private readonly StyleCatalog _styles;
    private readonly NumberFormatCatalog _builtInFormats = new();
    private readonly ICellPresenter _presenter;
    private readonly IHeaderFooterFields _fields;
    private readonly SheetPrintOptions _options;
    private readonly List<SheetPage> _pages = [];
    private readonly DateTimeOffset _printedAt;
    private readonly IConditionalAppearanceSource _conditional;
    private readonly ConditionalCellPainter _conditionalPainter;
    private readonly ISheetCellTextPainter _cellText;

    private const double IndentPoints = 6;
    private static readonly Twip HeadingHeight = Twip.FromPoints(12);
    private static readonly Twip HeadingWidth = Twip.FromPoints(28);
    private static readonly PrintFont HeadingFont = new("Helvetica", 8);
    private static readonly PrintColor HeadingBackground = new(238, 241, 246);

    public SheetPrintDocument(
        Worksheet sheet,
        StyleCatalog styles,
        ICellPresenter presenter,
        IHeaderFooterFields fields,
        SheetPrintOptions options,
        TimeProvider? time = null,
        IConditionalAppearanceSource? conditional = null,
        ConditionalCellPainter? conditionalPainter = null,
        ISheetObjectExtent? extent = null,
        IObjectPathBuilder? paths = null,
        ISheetObjectImages? images = null,
        IJobPageNumbering? numbering = null,
        ISheetCellTextPainter? cellText = null,
        ISheetCommentPrinter? comments = null,
        ISheetSparklines? sparklines = null,
        ISheetSparklinePainter? sparklinePainter = null)
    {
        _sparklines = sparklines ?? new SheetSparklines();
        _sparklinePainter = sparklinePainter ?? new SheetSparklinePainter();
        _comments = comments ?? new SheetCommentPrinter();
        _cellText = cellText ?? new SheetCellTextPainter();
        _numbering = numbering ?? new OwnPageNumbering(options?.Setup.FirstPageNumber);
        _images = images ?? new NoSheetObjectImages();
        _paths = paths ?? new ObjectPathBuilder();
        _extent = extent ?? new SheetObjectExtent();
        _conditional = conditional ?? new NoConditionalAppearance();
        _conditionalPainter = conditionalPainter ?? new ConditionalCellPainter();
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        _styles = styles ?? throw new ArgumentNullException(nameof(styles));
        _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _printedAt = (time ?? TimeProvider.System).GetLocalNow();

        _sparklineCells = [.. _sparklines.Cells(_sheet)];
        _area = ResolvedArea();
        _scale = EffectiveScale();
        _direction = new SheetPageDirection(_sheet.RightToLeft, new DocumentRect(
            Setup.ContentArea.Left, Setup.ContentArea.Top,
            new Twip((int)(Setup.ContentArea.Width.Value / _scale)), new Twip((int)(Setup.ContentArea.Height.Value / _scale))));
        Paginate();
        _commentPages = Setup.PrintComments == CommentPrinting.AtEnd && _sheet.Comments.Count > 0
            ? _comments.EndPages(_sheet, Area, Setup.ContentArea)
            : [];
    }

    private readonly ISheetSparklines _sparklines;

    private readonly ISheetSparklinePainter _sparklinePainter;

    private readonly HashSet<CellAddress> _sparklineCells;

    private readonly ISheetCommentPrinter _comments;

    private readonly IReadOnlyList<IReadOnlyList<string>> _commentPages;

    private readonly double _scale = 1;

    private readonly SheetPageDirection _direction;

    public double Scale => _scale;

    private double EffectiveScale()
    {
        var requested = double.IsFinite(Setup.Scale) && Setup.Scale > 0 ? Math.Clamp(Setup.Scale, MinimumScale, 4) : 1;
        if (!Setup.FitsToPages || Area is not { } area) return requested;
        if (Fits(area, 1)) return 1;
        if (!Fits(area, MinimumScale)) return MinimumScale;

        var low = MinimumScale;
        var high = 1.0;
        for (var step = 0; step < FitSearchSteps; step++)
        {
            var middle = (low + high) / 2;
            if (Fits(area, middle)) low = middle;
            else high = middle;
        }

        return low;
    }

    private bool Fits(CellRange area, double scale)
    {
        var (columns, rows) = Slices(area, scale);
        return (Setup.FitToWidthPages is not > 0 || columns.Count <= Setup.FitToWidthPages)
            && (Setup.FitToHeightPages is not > 0 || rows.Count <= Setup.FitToHeightPages);
    }

    private const double MinimumScale = 0.1;

    private const int FitSearchSteps = 12;

    public PageSetup Setup => _options.Setup;

    public int PageCount => _pages.Count + _commentPages.Count;

    public IReadOnlyList<SheetPage> Pages => _pages;

    private readonly ISheetObjectExtent _extent;

    private readonly CellRange? _area;

    private CellRange? Area => _area;

    private CellRange? ResolvedArea()
    {
        if (_options.Area is not { } requested) return PrintedRange();
        if (!requested.IsWholeColumns && !requested.IsWholeRows) return requested;
        if (PrintedRange() is not { } used || !used.IntersectsWith(requested)) return null;
        return new CellRange(
            new CellAddress(
                requested.IsWholeColumns ? Math.Max(requested.Start.Row, used.Start.Row) : requested.Start.Row,
                requested.IsWholeRows ? Math.Max(requested.Start.Column, used.Start.Column) : requested.Start.Column),
            new CellAddress(
                requested.IsWholeColumns ? Math.Min(requested.End.Row, used.End.Row) : requested.End.Row,
                requested.IsWholeRows ? Math.Min(requested.End.Column, used.End.Column) : requested.End.Column));
    }

    private CellRange? PrintedRange()
    {
        CellRange? printed = null;
        foreach (var part in new[] { _sheet.UsedRange(), _extent.CoverOfAll(_sheet) }.Concat(_sparklineCells.Select(cell => (CellRange?)CellRange.Single(cell))))
            if (part is { } range) printed = printed is { } found ? Covering(found, range) : range;
        return printed;
    }

    private CellRange Covering(CellRange first, CellRange second) => new(
        new CellAddress(Math.Min(first.Start.Row, second.Start.Row), Math.Min(first.Start.Column, second.Start.Column)),
        new CellAddress(Math.Max(first.End.Row, second.End.Row), Math.Max(first.End.Column, second.End.Column)));

    private void Paginate()
    {
        if (Area is not { } area) return;

        var (columns, rows) = Slices(area, _scale);
        if (columns.Count == 0 || rows.Count == 0) return;

        var number = 1;

        if (Setup.Order == PageOrder.DownThenAcross)
            foreach (var column in columns)
                foreach (var row in rows)
                    _pages.Add(new SheetPage(column, row, number++));
        else
            foreach (var row in rows)
                foreach (var column in columns)
                    _pages.Add(new SheetPage(column, row, number++));
    }

    private (IReadOnlyList<BandSlice> Columns, IReadOnlyList<BandSlice> Rows) Slices(CellRange area, double scale)
    {
        var paginator = new BandPaginator();
        var content = ContentArea(scale);

        var columns = paginator.Split(
            new ColumnBand(_sheet.Layout, area.Start.Column, area.End.Column, ManualBreaks(_options.ColumnBreaks)),
            content.Width, RepeatedColumns(area));

        var rows = paginator.Split(
            new RowBand(_sheet.Layout, area.Start.Row, area.End.Row, ManualBreaks(_options.RowBreaks)),
            content.Height, RepeatedRows(area));

        return (columns, rows);
    }

    private IReadOnlySet<int>? ManualBreaks(IReadOnlySet<int>? breaks) => Setup.FitsToPages ? null : breaks;

    private DocumentRect ContentArea() => ContentArea(_scale);

    private DocumentRect ContentArea(double scale)
    {
        var physical = Setup.ContentArea;
        var area = new DocumentRect(
            physical.Left, physical.Top,
            new Twip((int)(physical.Width.Value / scale)), new Twip((int)(physical.Height.Value / scale)));
        if (!Setup.PrintHeadings) return area;

        return new DocumentRect(
            area.Left + HeadingWidth, area.Top + HeadingHeight,
            area.Width - HeadingWidth, area.Height - HeadingHeight);
    }

    private readonly IObjectPathBuilder _paths;
    private readonly ISheetObjectImages _images;
    private readonly IJobPageNumbering _numbering;

    public string? Language => _sheet.Owner?.TextLanguage;

    public PrintPageLabel? PageLabel(int index) =>
        index >= 0 && index < PageCount ? new PrintPageLabel(PageLabelStyle.Decimal, Math.Max(1, _numbering.For(this, index).Number)) : null;

    public void PaintPage(int index, IPageCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentOutOfRangeException.ThrowIfNegative(index);

        if (index >= PageCount) return;

        if (index == 0 && !string.IsNullOrWhiteSpace(_sheet.Name)) canvas.MarkHeading(1, _sheet.Name, 0);

        canvas.Tag(null);
        var sheetTag = new PrintTag("sheet:" + _sheet.Name, PrintRole.Sheet) { Alternate = _sheet.Name };
        var numbered = _numbering.For(this, index);
        if (index >= _pages.Count)
        {
            PaintBand(canvas, Setup.HeaderArea, Setup.HeaderOn(numbered.StartsSection, numbered.Number), numbered, TextBaseline.Top);
            PaintBand(canvas, Setup.FooterArea, Setup.FooterOn(numbered.StartsSection, numbered.Number), numbered, TextBaseline.Bottom);
            canvas.Tag(new PrintTag($"sheet:{_sheet.Name}:notes:{index}", PrintRole.Note, sheetTag));
            _comments.PaintEndPage(canvas, _commentPages[index - _pages.Count], Setup.ContentArea);
            return;
        }

        var page = _pages[index];

        PaintBand(canvas, Setup.HeaderArea, Setup.HeaderOn(numbered.StartsSection, numbered.Number), numbered, TextBaseline.Top);
        PaintBand(canvas, Setup.FooterArea, Setup.FooterOn(numbered.StartsSection, numbered.Number), numbered, TextBaseline.Bottom);

        var origin = ContentArea();
        canvas = new ScaledPageCanvas(canvas, _scale,
            new DocumentPoint(Setup.ContentArea.Left, Setup.ContentArea.Top), Centring(page));

        canvas.Tag(null);
        if (Setup.PrintHeadings) PaintHeadings(canvas, page, origin);

        var tableTag = new PrintTag($"sheet:{_sheet.Name}:table", PrintRole.Table, sheetTag);
        var titleRows = Area is { } printed && RepeatedRows(printed) is { } repeated ? repeated : (BandSlice?)null;
        var titleColumns = Area is { } columnArea && RepeatedColumns(columnArea) is { } repeatedColumns ? repeatedColumns : (BandSlice?)null;

        var y = origin.Top;
        var firstRow = true;

        var rowTops = new Dictionary<int, Twip>();
        var columnLefts = new Dictionary<int, Twip>();
        var rows = RowsOf(page).ToList();
        var columns = ColumnsOf(page).ToList();

        foreach (var row in rows)
        {
            var height = _sheet.Layout.RowHeight(row);
            var x = origin.Left;
            var firstColumn = true;

            rowTops[row] = y;
            var rowTag = new PrintTag($"{tableTag.Key}:r{row}", PrintRole.TableRow, tableTag);
            var header = titleRows is { } titles && row >= titles.First && row <= titles.Last;
            var repeatedRow = row < page.Rows.First;

            for (var position = 0; position < columns.Count; position++)
            {
                var column = columns[position];
                var width = _sheet.Layout.ColumnWidth(column);
                columnLefts[column] = x;

                var address = new CellAddress(row, column);
                var rowHeader = titleColumns is { } sideTitles && column >= sideTitles.First && column <= sideTitles.Last;
                var cellTag = repeatedRow || column < page.Columns.First ? null : CellTag(rowTag, column, header, rowHeader);

                if (_sheet.Merges.At(address) is { } region)
                {
                    if (IsFirstOnPage(region, address, rows, columns))
                    {
                        var visible = new DocumentRect(
                            x, y, SpanOnPage(columns, region.Start.Column, region.End.Column, ColumnWidthOf),
                            SpanOnPage(rows, region.Start.Row, region.End.Row, RowHeightOf));

                        var whole = new DocumentRect(
                            x - Visible(region.Start.Column, column - 1, _sheet.Layout.IsColumnHidden, ColumnWidthOf),
                            y - Visible(region.Start.Row, row - 1, _sheet.Layout.IsRowHidden, RowHeightOf),
                            Visible(region.Start.Column, region.End.Column, _sheet.Layout.IsColumnHidden, ColumnWidthOf),
                            Visible(region.Start.Row, region.End.Row, _sheet.Layout.IsRowHidden, RowHeightOf));

                        PaintCell(new ClippedPageCanvas(canvas, _direction.Placed(visible)), region.Start, _direction.Placed(whole), firstRow, firstColumn, null, Spanned(cellTag, region));
                    }
                }
                else
                {
                    PaintCell(canvas, address, _direction.Placed(new DocumentRect(x, y, width, height)), firstRow, firstColumn,
                        (columns, position), cellTag);
                }

                firstColumn = false;
                x += width;
            }

            firstRow = false;
            y += height;
        }

        PaintObjects(canvas, page, rows, columns, rowTops, columnLefts, origin, sheetTag);

        canvas.Tag(new PrintTag($"sheet:{_sheet.Name}:notes:{index}", PrintRole.Note, sheetTag));
        if (Setup.PrintComments == CommentPrinting.AsDisplayed) _comments.PaintDisplayed(canvas, _sheet, rowTops, columnLefts, _direction);
        canvas.Tag(null);
    }

    private PrintTag CellTag(PrintTag row, int column, bool header, bool rowHeader) =>
        new($"{row.Key}:c{column}", header || rowHeader ? PrintRole.TableHeader : PrintRole.TableCell, row)
        {
            Scope = header && rowHeader ? PrintHeaderScope.Both : rowHeader ? PrintHeaderScope.Row : PrintHeaderScope.Column,
        };

    private PrintTag? Spanned(PrintTag? tag, CellRange region) => tag is null ? null : tag with
    {
        ColumnSpan = Math.Max(1, Enumerable.Range(region.Start.Column, region.End.Column - region.Start.Column + 1).Count(column => !_sheet.Layout.IsColumnHidden(column))),
        RowSpan = Math.Max(1, Enumerable.Range(region.Start.Row, region.End.Row - region.Start.Row + 1).Count(row => !_sheet.Layout.IsRowHidden(row))),
    };

    private DocumentPoint Centring(SheetPage page)
    {
        var content = Setup.ContentArea;
        var x = 0;
        var y = 0;

        if (Setup.CenterHorizontally)
        {
            var used = ColumnsOf(page).Sum(column => (long)_sheet.Layout.ColumnWidth(column).Value)
                + (Setup.PrintHeadings ? HeadingWidth.Value : 0);
            x = (int)Math.Max(0, (content.Width.Value - used * _scale) / 2);
        }

        if (Setup.CenterVertically)
        {
            var used = RowsOf(page).Sum(row => (long)_sheet.Layout.RowHeight(row).Value)
                + (Setup.PrintHeadings ? HeadingHeight.Value : 0);
            y = (int)Math.Max(0, (content.Height.Value - used * _scale) / 2);
        }

        return new DocumentPoint(new Twip(_direction.RightToLeft ? -x : x), new Twip(y));
    }

    private Twip ColumnWidthOf(int column) => _sheet.Layout.ColumnWidth(column);

    private Twip RowHeightOf(int row) => _sheet.Layout.RowHeight(row);

    private static bool IsFirstOnPage(
        CellRange region, CellAddress address, IReadOnlyList<int> rows, IReadOnlyList<int> columns) =>
        address.Row == rows.First(row => row >= region.Start.Row && row <= region.End.Row)
        && address.Column == columns.First(column => column >= region.Start.Column && column <= region.End.Column);

    private static Twip Visible(int first, int last, Func<int, bool> hidden, Func<int, Twip> size)
    {
        var total = Twip.Zero;

        for (var index = first; index <= last; index++)
            if (!hidden(index))
                total += size(index);

        return total;
    }

    private static Twip SpanOnPage(IReadOnlyList<int> indices, int first, int last, Func<int, Twip> size)
    {
        var total = Twip.Zero;

        foreach (var index in indices)
            if (index >= first && index <= last)
                total += size(index);

        return total;
    }

    private void PaintObjects(
        IPageCanvas canvas, SheetPage page, IReadOnlyList<int> rows, IReadOnlyList<int> columns,
        IReadOnlyDictionary<int, Twip> rowTops, IReadOnlyDictionary<int, Twip> columnLefts, DocumentRect origin, PrintTag sheetTag)
    {
        if (_sheet.Objects.Count == 0) return;

        var bodyRow = rows.FirstOrDefault(row => row >= page.Rows.First, -1);
        var bodyColumn = columns.FirstOrDefault(column => column >= page.Columns.First, -1);
        if (bodyRow < 0 || bodyColumn < 0) return;

        var bodyTop = rowTops[bodyRow];
        var bodyLeft = columnLefts[bodyColumn];
        var body = _direction.Placed(new DocumentRect(
            bodyLeft, bodyTop,
            origin.Left + SpanOnPage(columns, 0, int.MaxValue, ColumnWidthOf) - bodyLeft,
            origin.Top + SpanOnPage(rows, 0, int.MaxValue, RowHeightOf) - bodyTop));
        var rowBase = _sheet.Layout.RowOffset(page.Rows.First).Value;
        var columnBase = _sheet.Layout.ColumnOffset(page.Columns.First).Value;

        foreach (var placed in _sheet.Objects.OrderBy(placed => placed.ZOrder))
        {
            var bounds = _direction.Placed(new DocumentRect(
                bodyLeft + new Twip(_sheet.Layout.ColumnOffset(placed.Anchor.Column).Value - columnBase) + placed.OffsetX,
                bodyTop + new Twip(_sheet.Layout.RowOffset(placed.Anchor.Row).Value - rowBase) + placed.OffsetY,
                placed.Size.Width, placed.Size.Height));

            if (bounds.IsEmpty || !bounds.IntersectsWith(body)) continue;

            var target = Inside(bounds, body) ? canvas : new ClippedPageCanvas(canvas, body);
            target.Tag(new PrintTag($"{sheetTag.Key}:object:{placed.Id}", PrintRole.Figure, sheetTag)
            {
                Alternate = new[] { placed.Content.Description, placed.Content.Title, placed.Content.Name }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)),
            });
            PaintObject(target, placed.Content, bounds);
            if (placed.Hyperlink is { Length: > 0 } link && !link.StartsWith('#')) canvas.MarkLink(Clipped(bounds, body), link);
        }
    }

    private void PaintObject(IPageCanvas target, PulseOffice.Document.Embedding.EmbeddedObject content, DocumentRect bounds)
    {
        if (_images.Paint(target, content, bounds)) return;
        if (_images.Image(content, bounds) is { } image) target.DrawImage(image.Image, image.Area);
        else _paths.Paint(target, content, bounds);
    }

    private static DocumentRect Clipped(DocumentRect shape, DocumentRect area)
    {
        var left = Math.Max(shape.Left.Value, area.Left.Value);
        var top = Math.Max(shape.Top.Value, area.Top.Value);
        var right = Math.Min(shape.Right.Value, area.Right.Value);
        var bottom = Math.Min(shape.Bottom.Value, area.Bottom.Value);
        return new DocumentRect(new Twip(left), new Twip(top), new Twip(Math.Max(0, right - left)), new Twip(Math.Max(0, bottom - top)));
    }

    private static bool Inside(DocumentRect shape, DocumentRect area) =>
        shape.Left.Value >= area.Left.Value && shape.Right.Value <= area.Right.Value
        && shape.Top.Value >= area.Top.Value && shape.Bottom.Value <= area.Bottom.Value;

    private BandSlice? RepeatedRows(CellRange area) =>
        _options.RepeatedRowRange
        ?? (_options.RepeatedRows > 0
            ? new BandSlice(area.Start.Row, Math.Min(area.End.Row, area.Start.Row + _options.RepeatedRows - 1))
            : null);

    private BandSlice? RepeatedColumns(CellRange area) =>
        _options.RepeatedColumnRange
        ?? (_options.RepeatedColumns > 0
            ? new BandSlice(area.Start.Column, Math.Min(area.End.Column, area.Start.Column + _options.RepeatedColumns - 1))
            : null);

    private IEnumerable<int> RowsOf(SheetPage page)
    {
        if (Area is not { } area) yield break;

        if (RepeatedRows(area) is { } titles)
            for (var row = titles.First; row <= titles.Last; row++)
                if (!_sheet.Layout.IsRowHidden(row) && row < page.Rows.First)
                    yield return row;

        for (var row = page.Rows.First; row <= page.Rows.Last; row++)
            if (!_sheet.Layout.IsRowHidden(row))
                yield return row;
    }

    private IEnumerable<int> ColumnsOf(SheetPage page)
    {
        if (Area is not { } area) yield break;

        if (RepeatedColumns(area) is { } titles)
            for (var column = titles.First; column <= titles.Last; column++)
                if (!_sheet.Layout.IsColumnHidden(column) && column < page.Columns.First)
                    yield return column;

        for (var column = page.Columns.First; column <= page.Columns.Last; column++)
            if (!_sheet.Layout.IsColumnHidden(column))
                yield return column;
    }

    private void PaintHeadings(IPageCanvas canvas, SheetPage page, DocumentRect origin)
    {
        var x = origin.Left;

        foreach (var column in ColumnsOf(page))
        {
            var width = _sheet.Layout.ColumnWidth(column);
            var bounds = _direction.Placed(new DocumentRect(x, origin.Top - HeadingHeight, width, HeadingHeight));

            canvas.FillRectangle(bounds, HeadingBackground);
            canvas.DrawText(CellAddress.ColumnName(column), bounds, HeadingFont, PrintColor.Black,
                TextAlignment.Center);

            x += width;
        }

        var y = origin.Top;

        foreach (var row in RowsOf(page))
        {
            var height = _sheet.Layout.RowHeight(row);
            var bounds = _direction.Placed(new DocumentRect(origin.Left - HeadingWidth, y, HeadingWidth, height));

            canvas.FillRectangle(bounds, HeadingBackground);
            canvas.DrawText((row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                bounds, HeadingFont, PrintColor.Black, TextAlignment.Center);

            y += height;
        }
    }

    private void PaintCell(
        IPageCanvas canvas, CellAddress address, DocumentRect bounds, bool firstRow, bool firstColumn,
        (IReadOnlyList<int> Columns, int Position)? place, PrintTag? tag)
    {
        canvas.Tag(tag);
        canvas.Tag(null);
        var cell = _sheet[address] with { StyleId = _sheet.StyleIdAt(address) };
        var appearance = _conditional.At(_sheet, address);
        var style = appearance.Over(_styles.Get(cell.StyleId));

        if (style.HideWhenPrinting)
        {
            if (Setup.PrintGridLines) PaintGridLines(canvas, bounds, firstRow, firstColumn, _direction.RightToLeft);
            return;
        }

        if (style.BackgroundHex is { } background)
            canvas.FillRectangle(bounds, PrintColor.FromHex(background));

        _conditionalPainter.PaintFill(canvas, appearance, bounds, _direction.RightToLeft);

        if (Setup.PrintGridLines) PaintGridLines(canvas, bounds, firstRow, firstColumn, _direction.RightToLeft);

        PaintBorders(canvas, style, bounds, _direction.RightToLeft);
        if (_sparklineCells.Contains(address) && _sparklines.At(_sheet, address) is { } sparkline) _sparklinePainter.Paint(canvas, sparkline, bounds);
        if (_sheet.Protection.HidesContentOf(style)) return;

        if (cell.Hyperlink is { Length: > 0 } link && !link.StartsWith('#')) canvas.MarkLink(bounds, link);

        _conditionalPainter.PaintIcon(canvas, appearance, bounds, _direction.RightToLeft);
        if (appearance.HideValue) return;
        if (appearance.IconIndex is not null)
        {
            var reserve = _conditionalPainter.IconReserve(bounds);
            bounds = bounds with { Left = _direction.RightToLeft ? bounds.Left : bounds.Left + reserve, Width = bounds.Width - reserve };
        }

        var formatted = _presenter.Present(cell, _styles, _sheet.Owner?.NumberFormats ?? _builtInFormats, CharactersIn(bounds.Width, style));
        if (formatted.Text.Length == 0) return;

        var color = PrintColor.FromName(formatted.ColorName) ?? PrintColor.FromHex(style.Font.ColorHex);

        var padding = Twip.FromPoints(2 + Math.Max(style.Indent, 0) * IndentPoints);

        var (toLeft, toRight) = Spill(address, style, place);
        var alignment = _cellText.AlignmentOf(style, formatted);
        var shown = new DocumentRect(bounds.Left - toLeft, bounds.Top, bounds.Width + toLeft + toRight, bounds.Height);
        if (alignment == TextAlignment.Center) toLeft = toRight = toLeft.Value > toRight.Value ? toLeft : toRight;
        else if (alignment == TextAlignment.Right) toRight = Twip.Zero;
        else toLeft = Twip.Zero;

        var text = new DocumentRect(
            bounds.Left - toLeft + padding, bounds.Top, bounds.Width + toLeft + toRight - padding * 2, bounds.Height);

        canvas.Tag(tag);
        using var clip = text.Left.Value < shown.Left.Value || text.Right.Value > shown.Right.Value ? canvas.Clip(shown) : null;
        _cellText.Paint(canvas, new SheetCellText(formatted, style, bounds, text, color));
        canvas.Tag(null);
    }

    private (Twip Left, Twip Right) Spill(CellAddress address, CellStyle style, (IReadOnlyList<int> Columns, int Position)? place)
    {
        if (place is not { } at || !_cellText.Spills(style) || _sheet.GetValue(address).Kind != Values.ValueKind.Text) return (Twip.Zero, Twip.Zero);

        var following = Reach(address, at.Columns.Skip(at.Position + 1), 1);
        var preceding = Reach(address, Enumerable.Range(1, at.Position).Select(back => at.Columns[at.Position - back]), -1);
        return _direction.RightToLeft ? (following, preceding) : (preceding, following);
    }

    private Twip Reach(CellAddress address, IEnumerable<int> neighbours, int step)
    {
        var total = 0;
        var expected = address.Column + step;

        foreach (var column in neighbours.Take(32))
        {
            if ((column - expected) * step < 0) break;

            for (; expected != column; expected += step)
                if (!_sheet.Layout.IsColumnHidden(expected)) return new Twip(total);

            var next = new CellAddress(address.Row, column);
            if (!_sheet.IsBlank(next) || _sheet.Merges.At(next) is not null) break;

            total += _sheet.Layout.ColumnWidth(column).Value;
            expected = column + step;
        }

        return new Twip(total);
    }

    private static double CharactersIn(Twip width, CellStyle style) =>
        Math.Max(width.ToPoints() / Math.Max(style.Font.Size * 0.55, 1), 1);

    private static void PaintGridLines(IPageCanvas canvas, DocumentRect bounds, bool firstRow, bool firstColumn, bool rightToLeft)
    {
        var thickness = Twip.FromPoints(0.25);

        canvas.DrawLine(
            new DocumentPoint(bounds.Left, bounds.Bottom),
            new DocumentPoint(bounds.Right, bounds.Bottom), PrintColor.Grid, thickness);

        var (leading, trailing) = rightToLeft ? (bounds.Right, bounds.Left) : (bounds.Left, bounds.Right);

        canvas.DrawLine(
            new DocumentPoint(trailing, bounds.Top),
            new DocumentPoint(trailing, bounds.Bottom), PrintColor.Grid, thickness);

        if (firstRow)
            canvas.DrawLine(
                new DocumentPoint(bounds.Left, bounds.Top),
                new DocumentPoint(bounds.Right, bounds.Top), PrintColor.Grid, thickness);

        if (firstColumn)
            canvas.DrawLine(
                new DocumentPoint(leading, bounds.Top),
                new DocumentPoint(leading, bounds.Bottom), PrintColor.Grid, thickness);
    }

    private static void PaintBorders(IPageCanvas canvas, CellStyle style, DocumentRect bounds, bool rightToLeft)
    {
        if (style.Borders.IsEmpty) return;

        Edge(style.Borders.Top, new DocumentPoint(bounds.Left, bounds.Top), new DocumentPoint(bounds.Right, bounds.Top));
        Edge(style.Borders.Bottom,
            new DocumentPoint(bounds.Left, bounds.Bottom), new DocumentPoint(bounds.Right, bounds.Bottom));
        var (leading, trailing) = rightToLeft ? (bounds.Right, bounds.Left) : (bounds.Left, bounds.Right);
        Edge(style.Borders.Left, new DocumentPoint(leading, bounds.Top), new DocumentPoint(leading, bounds.Bottom));
        Edge(style.Borders.Right, new DocumentPoint(trailing, bounds.Top), new DocumentPoint(trailing, bounds.Bottom));
        Edge(style.Borders.DiagonalUp, new DocumentPoint(leading, bounds.Bottom), new DocumentPoint(trailing, bounds.Top));
        Edge(style.Borders.DiagonalDown, new DocumentPoint(leading, bounds.Top), new DocumentPoint(trailing, bounds.Bottom));

        void Edge(BorderEdge edge, DocumentPoint from, DocumentPoint to)
        {
            if (!edge.IsVisible) return;
            canvas.DrawLine(from, to, PrintColor.FromHex(edge.ColorHex), edge.Width);
        }
    }

    private void PaintBand(
        IPageCanvas canvas, DocumentRect area, HeaderFooter band, JobPage page, TextBaseline baseline)
    {
        if (band.IsEmpty) return;

        var context = new PageContext(
            page.Number, page.Total, _options.DocumentName, _sheet.Name, _printedAt, _options.DocumentFolder);

        var font = new PrintFont("Helvetica", 9);

        Segment(band.Left, TextAlignment.Left);
        Segment(band.Center, TextAlignment.Center);
        Segment(band.Right, TextAlignment.Right);

        void Segment(string pattern, TextAlignment alignment)
        {
            if (string.IsNullOrEmpty(pattern)) return;

            canvas.DrawText(_fields.Expand(pattern, context), area, font, PrintColor.Black, alignment, baseline);
        }
    }
}
