using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Editing;

public sealed record LabelSheet(
    string Name,
    double PageWidth,
    double PageHeight,
    double Top,
    double Left,
    double Width,
    double Height,
    double HorizontalPitch,
    double VerticalPitch,
    int Columns,
    int Rows)
{
    public bool Fits =>
        Columns >= 1 && Rows >= 1 && Width > 0 && Height > 0
        && HorizontalPitch >= Width && VerticalPitch >= Height
        && Left >= 0 && Top >= 0
        && Left + (Columns - 1) * HorizontalPitch + Width <= PageWidth + 0.01
        && Top + (Rows - 1) * VerticalPitch + Height <= PageHeight + 0.01;
}

public interface ILabelSheets
{
    IReadOnlyList<LabelSheet> Sheets { get; }
}

public sealed class LabelSheets : ILabelSheets
{
    public IReadOnlyList<LabelSheet> Sheets { get; } =
    [
        new("Avery L7160", 210, 297, 15.15, 7.25, 63.5, 38.1, 66.04, 38.1, 3, 7),
        new("Avery L7161", 210, 297, 8.8, 7.25, 63.5, 46.6, 66.04, 46.6, 3, 6),
        new("Avery L7163", 210, 297, 15.15, 4.65, 99.1, 38.1, 101.6, 38.1, 2, 7),
        new("Avery L7165", 210, 297, 13.1, 4.65, 99.1, 67.7, 101.6, 67.7, 2, 4),
        new("A4 3 × 8 (70 × 37 mm)", 210, 297, 0.5, 0, 70, 37, 70, 37, 3, 8),
        new("A4 2 × 7 (105 × 42.3 mm)", 210, 297, 0.4, 0, 105, 42.3, 105, 42.3, 2, 7),
        new("A4 business cards 2 × 5 (85 × 55 mm)", 210, 297, 11, 15, 85, 55, 95, 55, 2, 5),
        new("Avery 5160", 215.9, 279.4, 12.7, 4.7625, 66.675, 25.4, 69.85, 25.4, 3, 10),
        new("Avery 5163", 215.9, 279.4, 12.7, 3.96875, 101.6, 50.8, 104.775, 50.8, 2, 5),
        new("Avery 5371 business cards", 215.9, 279.4, 12.7, 19.05, 88.9, 50.8, 88.9, 50.8, 2, 5),
    ];
}

public enum LabelLayout
{
    FullPage,
    Single,
}

public sealed record LabelRequest(string Text, LabelSheet Sheet, LabelLayout Layout)
{
    public int Row { get; init; }

    public int Column { get; init; }

    public bool Merge { get; init; }

    public IReadOnlyList<string> MergeColumns { get; init; } = [];
}

public interface ILabels
{
    TextDocument Build(LabelRequest request);
}

public sealed class Labels(ITextDocumentFactory documents, IMergeFieldText merging, IMergePlaceholder placeholder) : ILabels
{
    private const double CellInsetPoints = 4;

    private const double TrailingParagraphPoints = 1;

    private const double MillimetersPerPoint = 25.4 / 72;

    public TextDocument Build(LabelRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var sheet = request.Sheet;
        if (!sheet.Fits) throw new ArgumentException("The label sheet does not fit its page.", nameof(request));
        var document = documents.Create();
        var page = document.Styles.Page.Find(document.InitialPageStyle) ?? new PageStyle(document.InitialPageStyle);
        var right = Math.Max(0, sheet.PageWidth - sheet.Left - (sheet.Columns - 1) * sheet.HorizontalPitch - sheet.Width);
        var room = Math.Max(0, sheet.PageHeight - sheet.Top - (sheet.Rows - 1) * sheet.VerticalPitch - sheet.Height);
        var trailing = TrailingParagraphPoints * MillimetersPerPoint;
        var bottom = Math.Max(0, room - trailing);
        var lastRowHeight = sheet.Height - Math.Max(0, trailing - room);
        page.Size = new DocumentSize(Twip.FromMillimeters(sheet.PageWidth), Twip.FromMillimeters(sheet.PageHeight));
        page.Orientation = sheet.PageWidth > sheet.PageHeight ? PageOrientation.Landscape : PageOrientation.Portrait;
        page.Margins = new Margins(Twip.FromMillimeters(sheet.Left), Twip.FromMillimeters(sheet.Top), Twip.FromMillimeters(right), Twip.FromMillimeters(bottom));
        var lines = request.Text.ReplaceLineEndings("\n").Split('\n');
        var columnGap = sheet.HorizontalPitch - sheet.Width;
        var rowGap = sheet.VerticalPitch - sheet.Height;
        var widths = new List<Twip>();
        for (var column = 0; column < sheet.Columns; column++)
        {
            if (column > 0 && columnGap > 0.01) widths.Add(Twip.FromMillimeters(columnGap));
            widths.Add(Twip.FromMillimeters(sheet.Width));
        }
        var rows = new List<TableRow>();
        var labels = 0;
        for (var row = 0; row < sheet.Rows; row++)
        {
            if (row > 0 && rowGap > 0.01) rows.Add(Row(document, widths.Count, rowGap, _ => null));
            rows.Add(Row(document, widths.Count, row == sheet.Rows - 1 ? lastRowHeight : sheet.Height, cell =>
            {
                if (columnGap > 0.01 && cell % 2 == 1) return null;
                var column = columnGap > 0.01 ? cell / 2 : cell;
                if (request.Layout == LabelLayout.Single && (row != request.Row || column != request.Column)) return null;
                return Content(lines, request, labels++ > 0);
            }));
        }
        var table = new TableBlock(document.NextId("t"), rows, widths) { AllowSplit = false, Direct = new TableProperties { BorderWidth = 0 } };
        document.Body.Replace([table, new ParagraphBlock(document.NextId("p"), Trailing())]);
        return document;
    }

    private static TextParagraph Trailing() => new(string.Empty)
    {
        FontSize = TrailingParagraphPoints,
        LineHeight = ParagraphLineHeight.Exact(TrailingParagraphPoints),
        SpaceBefore = 0,
        SpaceAfter = 0,
        Explicit = ParagraphOverrides.LineSpacing | ParagraphOverrides.SpaceBefore | ParagraphOverrides.SpaceAfter,
    };

    private TableRow Row(TextDocument document, int cells, double height, Func<int, IReadOnlyList<TextParagraph>?> content) =>
        new(Enumerable.Range(0, cells).Select(cell =>
        {
            var paragraphs = content(cell) ?? [new TextParagraph(string.Empty)];
            return new TableCell(new BlockContainer(paragraphs.Select(paragraph => (Block)new ParagraphBlock(document.NextId("p"), paragraph))))
            {
                Padding = new CellPadding(CellInsetPoints / 2, 0, CellInsetPoints, CellInsetPoints),
                VerticalAlign = CellVerticalAlign.Middle,
            };
        }))
        {
            Height = Twip.FromMillimeters(height),
            MinimumHeight = false,
            AllowBreakAcrossPages = false,
        };

    private IReadOnlyList<TextParagraph> Content(IReadOnlyList<string> lines, LabelRequest request, bool advances)
    {
        var columns = request.Merge ? request.MergeColumns : [];
        var paragraphs = lines.Select(line => merging.Paragraph(line, columns)).ToList();
        if (!request.Merge || !advances) return paragraphs;
        var first = paragraphs[0];
        paragraphs[0] = first.WithRuns([new TextRun(placeholder.For("NEXT")) { Field = TextFieldKind.MergeNext }, .. first.EffectiveRuns()]);
        return paragraphs;
    }
}
