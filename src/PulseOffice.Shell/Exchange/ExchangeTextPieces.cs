using System.Globalization;
using System.Text;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Exchange;
using PulseOffice.Formats;
using PulseOffice.Foundation.Colors;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Text.Rich;

namespace PulseOffice.Shell;

public sealed record ExchangeTextPiece(IReadOnlyList<TextParagraph> Paragraphs, CellRangeContent? Table);

public sealed record ExchangeTextPieces(IReadOnlyList<ExchangeTextPiece> Pieces)
{
    public IEnumerable<CellRangeContent> Tables => Pieces.Select(piece => piece.Table).OfType<CellRangeContent>();

    public IEnumerable<TextParagraph> Paragraphs => Pieces.SelectMany(piece => piece.Paragraphs);

    public bool HasTable => Tables.Any();

    public bool IsOnlyTable => Tables.Count() == 1 && !Paragraphs.Any(paragraph => paragraph.Text.Trim().Length > 0);
}

public interface IExchangeTextReader
{
    ExchangeTextPieces? Read(ExchangePackage package);

    CellRangeContent Cells(ExchangeTextPieces pieces);
}

public sealed class ExchangeTextReader(ITextDocumentInterchange interchange, IHtmlTableGrids grids, ISpreadsheetLocale locale) : IExchangeTextReader
{
    public CellRangeContent Cells(ExchangeTextPieces pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        var rows = new List<IReadOnlyList<ExchangeCell>>();
        var merges = new List<ExchangeMerge>();
        var columns = Math.Max(1, pieces.Tables.Select(table => table.ColumnCount).DefaultIfEmpty(1).Max());
        foreach (var piece in pieces.Pieces)
        {
            if (piece.Table is { } table)
            {
                merges.AddRange(table.Merges.Select(merge => merge with { Row = merge.Row + rows.Count }));
                rows.AddRange(table.Rows.Select(row => (IReadOnlyList<ExchangeCell>)[.. row, .. Enumerable.Repeat(ExchangeCell.Empty, columns - row.Count)]));
                continue;
            }
            rows.AddRange(piece.Paragraphs.Select(paragraph => (IReadOnlyList<ExchangeCell>)[Cell(paragraph), .. Enumerable.Repeat(ExchangeCell.Empty, columns - 1)]));
        }
        return new CellRangeContent { SheetName = string.Empty, RowCount = rows.Count, ColumnCount = columns, Rows = rows, Merges = merges };
    }

    private ExchangeCell Cell(TextParagraph paragraph)
    {
        var text = paragraph.Text.Trim();
        var runs = paragraph.EffectiveRuns().Where(run => run.Text.Trim().Length > 0).ToList();
        var number = text.Length > 0 && double.TryParse(text, NumberStyles.Number, locale.Culture, out var parsed) ? parsed : (double?)null;
        return new ExchangeCell
        {
            Kind = text.Length == 0 ? ExchangeCellKind.Empty : number is null ? ExchangeCellKind.Text : ExchangeCellKind.Number,
            Text = text,
            Number = number ?? 0,
            Bold = runs.Count > 0 && runs.All(run => run.Bold),
            Italic = runs.Count > 0 && runs.All(run => run.Italic),
            Underline = runs.Count > 0 && runs.All(run => run.Underline),
            Strikethrough = runs.Count > 0 && runs.All(run => run.Strikethrough),
            FontFamily = Shared(runs, run => run.Font),
            FontSizePoints = runs.Select(run => run.FontSize).Distinct().ToList() is [{ } size] ? size : null,
            ColorHex = runs.Select(run => run.Color).Distinct().ToList() is [{ } color] ? new ArgbColor(color).ToHashedHex() : null,
            Horizontal = paragraph.Align switch
            {
                TextAlign.Center => ExchangeHorizontalAlignment.Center,
                TextAlign.Right => ExchangeHorizontalAlignment.Right,
                TextAlign.Justify => ExchangeHorizontalAlignment.Justify,
                _ => ExchangeHorizontalAlignment.General,
            },
        };
    }

    private string? Shared(IReadOnlyList<TextRun> runs, Func<TextRun, string?> value) =>
        runs.Select(value).Distinct(StringComparer.Ordinal).ToList() is [{ } only] ? only : null;

    public ExchangeTextPieces? Read(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Content is not null) return null;
        var html = package.TextOf(ExchangeFlavor.Html);
        var document = Parsed("html", html, Encoding.UTF8) ?? Parsed("rtf", package.TextOf(ExchangeFlavor.Rtf), Encoding.Latin1);
        if (document is null) return null;
        var tables = html is null ? [] : grids.Grids(package);
        var pieces = new List<ExchangeTextPiece>();
        var paragraphs = new List<TextParagraph>();
        var index = 0;
        Walk(document.Body, pieces, paragraphs, tables, ref index);
        Flush(pieces, paragraphs);
        Trim(pieces);
        return pieces.Count == 0 ? null : new ExchangeTextPieces(pieces);
    }

    private void Walk(BlockContainer container, List<ExchangeTextPiece> pieces, List<TextParagraph> paragraphs, IReadOnlyList<CellRangeContent> tables, ref int index)
    {
        foreach (var block in container.Blocks)
        {
            switch (block)
            {
                case ParagraphBlock paragraph:
                    paragraphs.Add(Resolved(paragraph.Content));
                    break;
                case SectionBlock section:
                    Walk(section.Content, pieces, paragraphs, tables, ref index);
                    break;
                case TableBlock table when index < tables.Count:
                    Flush(pieces, paragraphs);
                    pieces.Add(new ExchangeTextPiece([], tables[index++]));
                    break;
                case TableBlock table:
                    foreach (var cell in table.Rows.SelectMany(row => row.Cells).Where(cell => !cell.Covered))
                        Walk(cell.Content, pieces, paragraphs, tables, ref index);
                    break;
            }
        }
    }

    private void Flush(List<ExchangeTextPiece> pieces, List<TextParagraph> paragraphs)
    {
        if (paragraphs.Count == 0) return;
        pieces.Add(new ExchangeTextPiece([.. paragraphs], null));
        paragraphs.Clear();
    }

    private void Trim(List<ExchangeTextPiece> pieces)
    {
        for (var i = pieces.Count - 1; i >= 0; i--)
        {
            if (pieces[i].Table is not null) continue;
            var kept = pieces[i].Paragraphs.SkipWhile(Empty).Reverse().SkipWhile(Empty).Reverse().ToList();
            if (kept.Count == 0) pieces.RemoveAt(i);
            else pieces[i] = pieces[i] with { Paragraphs = kept };
        }
    }

    private bool Empty(TextParagraph paragraph) => paragraph.Text.Trim().Length == 0;

    private TextParagraph Resolved(TextParagraph paragraph) =>
        new TextParagraph(paragraph.Text) { Align = paragraph.Align, Bullet = paragraph.Bullet, Numbered = paragraph.Numbered, NumberFormat = paragraph.NumberFormat, BulletLevel = paragraph.BulletLevel }
            .WithRuns([.. paragraph.EffectiveRuns().Where(run => run.Text.Length > 0 || run.Field != TextFieldKind.None).Select(run => run with
            {
                Bold = run.Bold || paragraph.Bold,
                Italic = run.Italic || paragraph.Italic,
                Underline = run.Underline || paragraph.Underline,
                Strikethrough = run.Strikethrough || paragraph.Strikethrough,
                Color = run.Color ?? paragraph.Color,
            })]);

    private TextDocument? Parsed(string id, string? text, Encoding encoding) =>
        string.IsNullOrWhiteSpace(text) ? null : interchange.Read(id, encoding.GetBytes(text));
}
