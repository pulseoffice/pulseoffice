using PulseOffice.Documents.Layout.Tree;
using LayoutGlyphRun = PulseOffice.Documents.Layout.Tree.GlyphRun;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.UI.Rendering;

public sealed record PageMarks(bool FieldShadings)
{
    public bool FormattingMarks { get; init; }

    public bool Boundaries { get; init; }

    public bool Images { get; init; } = true;

    public Func<LineBox, uint?>? ChangeBar { get; init; }

    public Func<LineBox, int?>? LineNumber { get; init; }

    public PulseOffice.Documents.Styles.LineNumbering? Numbering { get; init; }

    public Func<string, uint?>? ParagraphSpotlight { get; init; }

    public Func<PulseOffice.Text.Rich.TextRun, string?>? FieldName { get; init; }

    public bool LabelsRightToLeft { get; init; }

    public Func<string, int, uint?>? RunSpotlight { get; init; }

    public Func<PulseOffice.Text.Rich.TextRun, uint?>? LinkInk { get; init; }

    public ILayoutVisitor? Structure { get; init; }

    public bool Printing { get; init; }

    public static readonly PageMarks None = new(false);
}

public interface IFolioViewMarks
{
    bool FieldShadings { get; set; }

    bool Comments { get; set; }

    bool ResolvedComments { get; set; }

    bool PrintComments { get; set; }

    bool FormattingMarks { get; set; }

    bool Boundaries { get; set; }

    bool Images { get; set; }

    PageMarks Current { get; }

    event EventHandler? Changed;
}

public sealed class FolioViewMarks : IFolioViewMarks
{
    private readonly IFormattingMarksPreference _formattingMarks;

    public FolioViewMarks(IFormattingMarksPreference formattingMarks)
    {
        _formattingMarks = formattingMarks;
        _formattingMarks.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool FieldShadings
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = true;

    public bool Comments
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = true;

    public bool ResolvedComments
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = true;

    public bool PrintComments { get; set; }

    public bool FormattingMarks
    {
        get => _formattingMarks.Show;
        set => _formattingMarks.Show = value;
    }

    public bool Boundaries
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = true;

    public bool Images
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = true;

    public PageMarks Current => new(FieldShadings) { FormattingMarks = FormattingMarks, Boundaries = Boundaries, Images = Images };

    public event EventHandler? Changed;
}

public interface IFolioLineNumberMarks
{
    PageMarks Apply(PageMarks marks, TextDocument document, DocumentLayout layout);
}

public sealed class FolioLineNumberMarks(PulseOffice.Documents.Layout.Queries.ILineNumbers numbers, PulseOffice.Documents.Blocks.IBlockTree tree, PulseOffice.Documents.Styles.IStyleResolver styles) : IFolioLineNumberMarks
{
    private (DocumentLayout Layout, PulseOffice.Documents.Styles.LineNumbering Numbering, IReadOnlyDictionary<string, int> Restarts, IReadOnlySet<string> Unnumbered, IReadOnlyDictionary<LineBox, int> Table)? _last;

    public PageMarks Apply(PageMarks marks, TextDocument document, DocumentLayout layout)
    {
        if (document.LineNumbering is not { } numbering) return marks;
        var (restarts, unnumbered) = Rules(document);
        var table = Table(layout, numbering, restarts, unnumbered);
        return marks with { Numbering = numbering, LineNumber = line => table.TryGetValue(line, out var number) ? number : null };
    }

    private (Dictionary<string, int> Restarts, HashSet<string> Unnumbered) Rules(TextDocument document)
    {
        var restarts = new Dictionary<string, int>(StringComparer.Ordinal);
        var unnumbered = new HashSet<string>(StringComparer.Ordinal);
        var byStyle = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            var content = paragraph.Content;
            if (content.LineNumberRestart is { } restart) restarts.TryAdd(paragraph.Id, restart);
            var styleName = content.StyleName ?? string.Empty;
            if (!byStyle.TryGetValue(styleName, out var styleNumbers))
                byStyle[styleName] = styleNumbers = styles.ResolveParagraphStyle(document.Styles, content.StyleName).Paragraph.NumberLines != false;
            if (!(content.NumberLines ?? styleNumbers)) unnumbered.Add(paragraph.Id);
        }
        return (restarts, unnumbered);
    }

    private IReadOnlyDictionary<LineBox, int> Table(DocumentLayout layout, PulseOffice.Documents.Styles.LineNumbering numbering, IReadOnlyDictionary<string, int> restarts, IReadOnlySet<string> unnumbered)
    {
        if (_last is { } last && ReferenceEquals(last.Layout, layout) && last.Numbering == numbering && last.Restarts.Count == restarts.Count
            && last.Restarts.All(pair => restarts.TryGetValue(pair.Key, out var value) && value == pair.Value) && last.Unnumbered.SetEquals(unnumbered)) return last.Table;
        var table = numbers.Number(layout, numbering, restarts, unnumbered);
        _last = (layout, numbering, restarts, unnumbered, table);
        return table;
    }
}

public interface IPageRenderer
{
    void Paint(IPageSurface surface, PageBox page, Func<string, PulseOffice.Document.Embedding.EmbeddedObject?>? contents = null, PageMarks? marks = null);
}

public sealed class PageRenderer(IBulletPictureObjects bulletPictures) : IPageRenderer
{
    public void Paint(IPageSurface surface, PageBox page, Func<string, PulseOffice.Document.Embedding.EmbeddedObject?>? contents = null, PageMarks? marks = null) =>
        page.Accept(Visitor(new PagePaint(surface, contents, marks ?? PageMarks.None, bulletPictures), marks?.Structure));

    private ILayoutVisitor Visitor(ILayoutVisitor paint, ILayoutVisitor? structure) =>
        structure is null ? paint : new LayoutVisitorPair(structure, paint);

    private sealed class PagePaint(IPageSurface surface, Func<string, PulseOffice.Document.Embedding.EmbeddedObject?>? contents, PageMarks marks, IBulletPictureObjects bulletPictures) : ILayoutVisitor
    {
        private const uint Ink = 0xFF000000;

        private const uint FieldShade = 0xFFD8D8D8;

        private const uint Light = 0xFFFFFFFF;

        private const uint Dark = 0xFF808080;

        private const uint Boundary = 0xFFC0C4CC;

        private const uint Mark = 0xFF3B82C4;
        private const uint Shade = 0x403B82C4;

        private double _barX;

        private const double LineNumberSize = 8;

        private LayoutRect _content;

        private IReadOnlyList<AreaBox> _columns = [];

        public void VisitPage(PageBox page)
        {
            _content = page.Content;
            _columns = page.Columns;
            _barX = Math.Max(4, page.Content.X - 14);
            if (marks.Boundaries) surface.Frame(page.Content, Boundary, 0.5);
        }

        public void VisitLine(LineBox line)
        {
            surface.BeginArtifact();
            if (marks.ParagraphSpotlight?.Invoke(line.ParagraphId) is { } tint)
            {
                surface.Fill(new LayoutRect(line.Left, line.Top, Math.Max(line.Line.Width, 4), line.Line.Height), (tint & 0x00FFFFFF) | 0x30000000);
                surface.Fill(new LayoutRect(_content.X - 9, line.Top, 4, line.Line.Height), tint);
            }
            if (marks.FormattingMarks) FormattingMarks(line);
            if (marks.Numbering is { } numbering && marks.LineNumber?.Invoke(line) is { } number && number % Math.Max(1, numbering.Increment) == 0)
                LineNumber(line, number, numbering);
            if ((line.Story == StoryKind.Body || line.Story == StoryKind.Cell) && marks.ChangeBar?.Invoke(line) is { } color)
                surface.Line(_barX, line.Top, _barX, line.Top + line.Line.Height, color, 1.5);
            surface.EndArtifact();
        }

        private void FormattingMarks(LineBox line)
        {
            var size = line.Line.Runs.FirstOrDefault()?.Font.Size ?? 12;
            var middle = line.Baseline - size * 0.3;
            foreach (var run in line.Line.Runs)
            {
                var x = line.Left + run.X;
                if (run.Kind == GlyphRunKind.Tab)
                {
                    var end = x + Math.Max(run.Width - 1, 3);
                    surface.Line(x + 1, middle, end, middle, Mark, 0.5);
                    surface.Line(end - 2, middle - 2, end, middle, Mark, 0.5);
                    surface.Line(end - 2, middle + 2, end, middle, Mark, 0.5);
                    continue;
                }
                if (run.Kind != GlyphRunKind.Text) continue;
                for (var index = 0; index < run.Text.Length && index < run.Advances.Count; index++)
                {
                    var character = run.Text[index];
                    var advance = run.Advances[index];
                    if (character is ' ' or '\u00A0' or '\u202F')
                    {
                        var centre = x + advance / 2;
                        var dot = character == ' ' ? 0.9 : 1.4;
                        surface.Fill(new LayoutRect(centre - dot / 2, middle - dot / 2, dot, dot), Mark);
                    }
                    if (character is '\u00A0' or '\u202F' or '\u2011')
                        surface.Fill(new LayoutRect(x, line.Baseline - size * 0.8, Math.Max(advance, 1), size), Shade);
                    else if (character is '\u200B' or '\u2060' or '\uFEFF')
                    {
                        surface.Line(x, line.Baseline - size * 0.75, x, line.Baseline, Mark, 0.5);
                        if (character != '\u200B') surface.Line(x - 1.2, line.Baseline - size * 0.75, x + 1.2, line.Baseline - size * 0.75, Mark, 0.5);
                    }
                    else if (character == '\u00AD')
                    {
                        surface.Line(x - 1.5, middle, x + 1.5, middle, Mark, 0.5);
                        surface.Line(x + 1.5, middle, x + 1.5, middle + 1.5, Mark, 0.5);
                    }
                    x += advance;
                }
            }
            var last = line.Line.Runs.LastOrDefault();
            var after = line.Left + (last is null ? 0 : last.X + last.Width) + 1.5;
            if (line.Line.IsLast) Pilcrow(after, line.Baseline, size);
            else if (line.Line.Forced) Return(after, middle, size);
        }

        private void Ruby(LayoutGlyphRun run, string ruby, double x, double baseline, uint ink)
        {
            var size = run.Font.Size * 0.5;
            var advances = ruby.Select(character => character >= '\u2E80' ? size : size * 0.55).ToList();
            var width = advances.Sum();
            var glyphs = new LayoutGlyphRun(GlyphRunKind.Text, run.Font with { Size = size }, ruby, 0, 0, 0, advances);
            surface.Glyphs(glyphs, x + (run.Width - width) / 2, baseline - run.Font.Size * 0.95, ink);
        }

        private readonly List<List<(double Left, double Right)>> _labelRows = [];
        private readonly HashSet<PulseOffice.Text.Rich.TextRun> _labelledFields = new(ReferenceEqualityComparer.Instance);
        private LineBox? _labelLine;

        private void FieldLabel(PulseOffice.Text.Rich.TextRun field, string label, LineBox line)
        {
            if (!ReferenceEquals(_labelLine, line))
            {
                if (_labelLine?.ParagraphId != line.ParagraphId) _labelledFields.Clear();
                _labelLine = line;
                _labelRows.Clear();
            }
            if (!_labelledFields.Add(field)) return;
            var pieces = line.Line.Runs.Where(run => run.Kind == GlyphRunKind.Text && ReferenceEquals(run.Style, field)).ToList();
            var size = Math.Max(5, pieces[0].Font.Size * 0.55);
            var width = surface.LabelWidth(new PageLabel(label, size, marks.LabelsRightToLeft)) + 3;
            var left = line.Left + (line.Line.RightToLeft ? pieces.Max(run => run.X + run.Width) - width : pieces.Min(run => run.X));
            var row = _labelRows.FindIndex(taken => taken.All(other => left >= other.Right + 1 || left + width + 1 <= other.Left));
            if (row < 0)
            {
                row = _labelRows.Count;
                _labelRows.Add([]);
            }
            _labelRows[row].Add((left, left + width));
            var top = line.Top - (size + 2) * (row + 1) + 1;
            surface.Fill(new LayoutRect(left, top, width, size + 1.5), 0xE6DBEAFE);
            surface.Label(new PageLabel(label, size, marks.LabelsRightToLeft), left + 1.5, top + size * 0.85, 0xFF1E40AF);
        }

        private void LineNumber(LineBox line, int number, PulseOffice.Documents.Styles.LineNumbering numbering)
        {
            var font = line.Line.Runs.FirstOrDefault()?.Font ?? new PulseOffice.Documents.Layout.Measurement.FontKey("Liberation Serif", 10, false, false);
            var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var advances = text.Select(_ => LineNumberSize * 0.55).ToList();
            var width = advances.Sum();
            var column = ColumnOf(line);
            var x = numbering.Side == PulseOffice.Documents.Styles.LineNumberSide.Right ? column.Right + numbering.Distance : column.X - numbering.Distance - width;
            var run = new LayoutGlyphRun(GlyphRunKind.Text, font with { Size = LineNumberSize, Bold = false, Italic = false }, text, 0, 0, 0, advances);
            surface.Glyphs(run, x, line.Baseline, 0xFF6B7280);
        }

        private LayoutRect ColumnOf(LineBox line)
        {
            if (line.Story != StoryKind.Body) return _content;
            foreach (var area in _columns)
            {
                var bounds = area.Bounds;
                if (line.Left >= bounds.X - 0.5 && line.Left < bounds.Right && line.Top >= bounds.Y - 0.5 && line.Top < bounds.Bottom) return bounds;
            }
            return _content;
        }

        private void Pilcrow(double x, double baseline, double size)
        {
            var height = size * 0.7;
            var top = baseline - height;
            var bowl = height * 0.45;
            surface.Fill(new LayoutRect(x, top, bowl, bowl), Mark);
            surface.Line(x + bowl, top, x + bowl, baseline, Mark, 0.6);
            surface.Line(x + bowl + 1.6, top, x + bowl + 1.6, baseline, Mark, 0.6);
            surface.Line(x + bowl * 0.5, top + 0.3, x + bowl + 2.2, top + 0.3, Mark, 0.6);
        }

        private void Return(double x, double middle, double size)
        {
            var width = size * 0.5;
            surface.Line(x + width, middle - size * 0.3, x + width, middle, Mark, 0.6);
            surface.Line(x, middle, x + width, middle, Mark, 0.6);
            surface.Line(x, middle, x + 2, middle - 2, Mark, 0.6);
            surface.Line(x, middle, x + 2, middle + 2, Mark, 0.6);
        }

        public void VisitRun(LayoutGlyphRun run, LineBox line)
        {
            if (run.Kind is GlyphRunKind.Object) return;
            var style = run.Style;
            if (style?.Hidden == true && run.Kind is not GlyphRunKind.Label) return;
            var x = line.Left + run.X;
            var baseline = line.Baseline - run.BaselineShift;
            surface.BeginArtifact();
            if (marks.FieldShadings && style?.Field is { } field && field != PulseOffice.Text.Rich.TextFieldKind.None && run.Kind == GlyphRunKind.Text)
                surface.Fill(BesideText(run, x, baseline, line), FieldShade);
            surface.EndArtifact();
            if (style?.Highlight is { } highlight && highlight >> 24 != 0) surface.Fill(new LayoutRect(x, line.Top, run.Width, line.Line.Height), highlight);
            if (style?.Border is { Line: { Width: > 0 } edge } && run.Kind == GlyphRunKind.Text)
                surface.Frame(new LayoutRect(x, line.Top, run.Width, line.Line.Height), edge.Color, edge.Width,
                    edge.Style switch { PulseOffice.Text.Rich.BorderLineStyle.Dotted => PageStroke.Dotted, PulseOffice.Text.Rich.BorderLineStyle.Dashed => PageStroke.Dashed, _ => PageStroke.Solid });
            surface.BeginArtifact();
            if (run.Kind == GlyphRunKind.Text && style is { Field: not PulseOffice.Text.Rich.TextFieldKind.None } named && marks.FieldName?.Invoke(named) is { Length: > 0 } label)
                FieldLabel(named, label, line);
            if (run.Kind == GlyphRunKind.Text && marks.RunSpotlight?.Invoke(line.ParagraphId, run.SourceOffset) is { } spot)
                surface.Fill(new LayoutRect(x, line.Top, run.Width, line.Line.Height), (spot & 0x00FFFFFF) | 0x50000000);
            surface.EndArtifact();
            if (run.Kind == GlyphRunKind.Label && run.Picture is { } picture)
            {
                BulletPicture(picture, x, baseline);
                return;
            }
            var ink = (style is null ? null : marks.LinkInk?.Invoke(style)) ?? style?.Color ?? Ink;
            if (run.Kind is GlyphRunKind.Text or GlyphRunKind.Label or GlyphRunKind.Hyphen or GlyphRunKind.Citation)
                Text(run, x, baseline, ink);
            if (run.Kind == GlyphRunKind.Text && style?.Ruby is { Length: > 0 } ruby) Ruby(run, ruby, x, baseline, ink);
            if (run.Kind == GlyphRunKind.Tab && run.Leader != PulseOffice.Text.Rich.TabLeader.None)
                surface.Line(x + 1, baseline, x + run.Width - 1, baseline, ink, 0.6, PageStroke.Dotted);
            if (style is null || run.Width <= 0) return;
            var thickness = Math.Max(0.5, run.Font.Size * 0.06);
            if (style.Underline || style.DoubleUnderline)
            {
                var y = baseline + run.Font.Size * 0.12;
                surface.Line(x, y, x + run.Width, y, ink, thickness);
                if (style.DoubleUnderline) surface.Line(x, y + thickness * 2, x + run.Width, y + thickness * 2, ink, thickness);
            }
            if (style.Strikethrough || style.DoubleStrikethrough)
            {
                var y = baseline - run.Font.Size * 0.28;
                if (style.DoubleStrikethrough)
                {
                    surface.Line(x, y - thickness, x + run.Width, y - thickness, ink, thickness);
                    surface.Line(x, y + thickness, x + run.Width, y + thickness, ink, thickness);
                }
                else surface.Line(x, y, x + run.Width, y, ink, thickness);
            }
            if (style.Overline)
            {
                var y = baseline - run.Font.Size * 0.85;
                surface.Line(x, y, x + run.Width, y, ink, thickness);
            }
        }

        private LayoutRect BesideText(LayoutGlyphRun run, double x, double baseline, LineBox line)
        {
            var height = run.Font.Size * 1.3;
            return line.Line.Height <= height
                ? new LayoutRect(x, line.Top, run.Width, line.Line.Height)
                : new LayoutRect(x, baseline - run.Font.Size, run.Width, height);
        }

        private void BulletPicture(PulseOffice.Text.Rich.ListBulletPicture picture, double x, double baseline)
        {
            var bounds = new LayoutRect(x, baseline - picture.Height, picture.Width, picture.Height);
            if (marks.Images) surface.Embedded(bulletPictures.For(picture), bounds, new ObjectTransform(0));
            else surface.Frame(bounds, Boundary, 0.75);
        }

        private void Text(LayoutGlyphRun run, double x, double baseline, uint ink)
        {
            var style = run.Style;
            var offset = Math.Max(0.5, run.Font.Size / 24);
            switch (style?.Relief)
            {
                case PulseOffice.Text.Rich.FontRelief.Embossed:
                    surface.Glyphs(run, x - offset, baseline - offset, Light);
                    surface.Glyphs(run, x + offset, baseline + offset, Dark);
                    break;
                case PulseOffice.Text.Rich.FontRelief.Engraved:
                    surface.Glyphs(run, x - offset, baseline - offset, Dark);
                    surface.Glyphs(run, x + offset, baseline + offset, Light);
                    break;
                default:
                    if (style?.Shadow == true) surface.Glyphs(run, x + offset * 1.5, baseline + offset * 1.5, Dark);
                    break;
            }
            if (style?.Outline == true && style.Relief is not (PulseOffice.Text.Rich.FontRelief.Embossed or PulseOffice.Text.Rich.FontRelief.Engraved))
            {
                Hollow(run, x, baseline, ink);
                return;
            }
            var color = style?.Relief is PulseOffice.Text.Rich.FontRelief.Embossed or PulseOffice.Text.Rich.FontRelief.Engraved ? Paper(ink) : ink;
            switch (style?.Rotation)
            {
                case 90:
                    surface.RotatedGlyphs(Turned(run), x + run.Width * 0.75, baseline, color, 90);
                    break;
                case 270:
                    surface.RotatedGlyphs(Turned(run), x + run.Width * 0.25, baseline - Natural(run), color, 270);
                    break;
                default:
                    surface.Glyphs(run, x, baseline, color);
                    break;
            }
        }

        private double Natural(LayoutGlyphRun run) => run.TurnedAdvances?.Sum() ?? run.Font.Size * 0.6 * run.Text.Length;

        private LayoutGlyphRun Turned(LayoutGlyphRun run) => run.TurnedAdvances is { } natural ? run with { Advances = natural } : run;

        private readonly List<(LayoutRect Bounds, uint Fill)> _fills = [];

        private uint Behind(double x, double y)
        {
            for (var index = _fills.Count - 1; index >= 0; index--)
                if (_fills[index].Bounds.Contains(x, y)) return _fills[index].Fill;
            return Light;
        }

        private void Hollow(LayoutGlyphRun run, double x, double baseline, uint ink)
        {
            var stroke = Math.Max(0.3, run.Font.Size / 40);
            for (var step = 0; step < 8; step++)
            {
                var angle = step * Math.PI / 4;
                surface.Glyphs(run, x + stroke * Math.Cos(angle), baseline + stroke * Math.Sin(angle), ink);
            }
            surface.Glyphs(run, x, baseline, Behind(x, baseline));
        }

        private uint Paper(uint ink) => ink == Ink ? 0xFFE6E6E6 : ink;

        public void VisitDecoration(DecorationBox decoration)
        {
            var bounds = decoration.Bounds;
            switch (decoration.Kind)
            {
                case DecorationKind.ParagraphBackground when decoration.Area is { } area:
                    surface.Area(bounds, area);
                    break;
                case DecorationKind.ParagraphBackground or DecorationKind.CellBackground or DecorationKind.PageBackground or DecorationKind.SectionBackground when decoration.Color is { } fill && fill >> 24 != 0:
                    surface.Fill(bounds, fill);
                    if (fill >> 24 == 0xFF) _fills.Add((bounds, fill));
                    if (decoration.Kind == DecorationKind.PageBackground) surface.Backdrop(fill);
                    break;
                case DecorationKind.TextGrid when decoration.Grid is { } grid && (marks.Printing ? grid.Print : grid.Display):
                    TextGrid(bounds, grid);
                    break;
                case DecorationKind.ColumnSeparator when bounds.Height > 0:
                    Border(decoration);
                    break;
                case DecorationKind.FootnoteSeparator:
                    var horizontal = bounds.Width >= bounds.Height;
                    surface.Line(bounds.X, bounds.Y, horizontal ? bounds.Right : bounds.X, horizontal ? bounds.Y : bounds.Bottom,
                        decoration.Color ?? Ink, Math.Max(0.5, decoration.StrokeWidth));
                    break;
                case DecorationKind.FrameBackground when decoration.Color is { } frameFill:
                surface.Fill(bounds, frameFill);
                break;
            case DecorationKind.FrameBorder:
                surface.Frame(bounds, decoration.Color ?? Ink, decoration.StrokeWidth);
                break;
            case DecorationKind.CellBorder when decoration.StrokeWidth > 0:
                    surface.Frame(bounds, decoration.Color ?? Ink, decoration.StrokeWidth);
                    break;
                case DecorationKind.ParagraphBorder or DecorationKind.PageBorder or DecorationKind.CellEdge when decoration.StrokeWidth > 0:
                    Border(decoration);
                    break;
            }
        }

        private void TextGrid(LayoutRect area, PulseOffice.Documents.Styles.PageTextGrid grid)
        {
            surface.BeginArtifact();
            var rows = Math.Min(Math.Max(1, grid.LinesPerPage), (int)Math.Floor(area.Height / grid.Pitch + 0.001));
            var bottom = area.Y + rows * grid.Pitch;
            for (var row = 0; row <= rows; row++)
            {
                var top = area.Y + row * grid.Pitch;
                surface.Line(area.X, top, area.Right, top, grid.Color, GridStroke);
                if (row < rows && grid.RubyHeight > 0) surface.Line(area.X, top + grid.RubyHeight, area.Right, top + grid.RubyHeight, grid.Color, GridStroke);
            }
            if (grid is { Mode: PulseOffice.Documents.Styles.TextGridMode.LinesAndCharacters, CharacterWidth: > 0 })
                for (var x = area.X; x <= area.Right + 0.001; x += grid.CharacterWidth)
                    surface.Line(x, area.Y, x, bottom, grid.Color, GridStroke);
            surface.EndArtifact();
        }

        private const double GridStroke = 0.5;

        private void Border(DecorationBox decoration)
        {
            var bounds = decoration.Bounds;
            var ink = decoration.Color ?? Ink;
            var horizontal = bounds.Width >= bounds.Height;
            var width = decoration.StrokeWidth;
            if (decoration.LineStyle == PulseOffice.Text.Rich.BorderLineStyle.Double)
            {
                var thin = Math.Max(0.25, width / 3);
                if (horizontal)
                {
                    surface.Line(bounds.X, bounds.Y + thin / 2, bounds.Right, bounds.Y + thin / 2, ink, thin);
                    surface.Line(bounds.X, bounds.Bottom - thin / 2, bounds.Right, bounds.Bottom - thin / 2, ink, thin);
                }
                else
                {
                    surface.Line(bounds.X + thin / 2, bounds.Y, bounds.X + thin / 2, bounds.Bottom, ink, thin);
                    surface.Line(bounds.Right - thin / 2, bounds.Y, bounds.Right - thin / 2, bounds.Bottom, ink, thin);
                }
                return;
            }
            var stroke = decoration.LineStyle switch
            {
                PulseOffice.Text.Rich.BorderLineStyle.Dotted => PageStroke.Dotted,
                PulseOffice.Text.Rich.BorderLineStyle.Dashed => PageStroke.Dashed,
                _ => PageStroke.Solid,
            };
            if (horizontal) surface.Line(bounds.X, bounds.Y + width / 2, bounds.Right, bounds.Y + width / 2, ink, width, stroke);
            else surface.Line(bounds.X + width / 2, bounds.Y, bounds.X + width / 2, bounds.Bottom, ink, width, stroke);
        }

        public void VisitWatermark(WatermarkBox watermark) =>
            surface.RotatedGlyphs(watermark.Run, watermark.X, watermark.Baseline, watermark.Color, watermark.Angle);

        public void LeaveObject(ObjectBox item) => surface.EndObject();

        public void VisitTurn(TurnedBox turn) => surface.BeginObject(turn.Bounds, turn.RotationDegrees);

        public void LeaveTurn(TurnedBox turn) => surface.EndObject();

        public void VisitObject(ObjectBox item)
        {
            PaintObject(item);
            surface.BeginObject(item.Bounds, item.RotationDegrees);
        }

        private void PaintObject(ObjectBox item)
        {
            if (contents?.Invoke(item.ObjectId) is not { } content)
            {
                if (marks.Boundaries && item.Lines.All(line => line.Line.End <= line.Line.Start)) surface.Frame(item.Bounds, Boundary, 0.5);
                return;
            }
            if (!marks.Images)
            {
                surface.Frame(item.Bounds, Boundary, 0.75);
                surface.Line(item.Bounds.X, item.Bounds.Y, item.Bounds.Right, item.Bounds.Bottom, Boundary, 0.5);
                surface.Line(item.Bounds.Right, item.Bounds.Y, item.Bounds.X, item.Bounds.Bottom, Boundary, 0.5);
                return;
            }
            surface.Embedded(content, item.Bounds, new ObjectTransform(item.RotationDegrees, item.FlipHorizontal, item.FlipVertical));
        }
    }
}
