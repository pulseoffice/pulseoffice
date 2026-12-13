using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Styles;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Colors;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.UI.Exchange;

public interface IFolioCellText
{
    bool HasText(CellRangeContent grid);

    DocumentFragment Fragment(CellRangeContent grid);
}

public sealed class FolioCellText : IFolioCellText
{
    private const string LineBreak = "\u2028";

    public bool HasText(CellRangeContent grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return grid.Rows.Any(row => row.Any(cell => cell.Text.Length > 0));
    }

    public DocumentFragment Fragment(CellRangeContent grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var paragraphs = Enumerable.Range(0, grid.RowCount).Select(row => new ParagraphBlock(
            "cell-row-" + row.ToString(System.Globalization.CultureInfo.InvariantCulture),
            new TextParagraph(string.Empty).WithRuns([.. Runs(grid, row)])));
        return new DocumentFragment(new BlockContainer([.. paragraphs]), new StyleSheet(), [], [], []);
    }

    private IEnumerable<TextRun> Runs(CellRangeContent grid, int row)
    {
        for (var column = 0; column < grid.ColumnCount; column++)
        {
            if (column > 0) yield return new TextRun("\t");
            if (grid.At(row, column) is { Text.Length: > 0 } cell) yield return Run(cell);
        }
    }

    private TextRun Run(ExchangeCell cell) => new(cell.Text.ReplaceLineEndings(LineBreak))
    {
        Bold = cell.Bold,
        Italic = cell.Italic,
        Underline = cell.Underline,
        Strikethrough = cell.Strikethrough,
        Font = cell.FontFamily is { Length: > 0 } family ? family : null,
        FontSize = cell.FontSizePoints is { } size && double.IsFinite(size) && size > 0 ? size : null,
        Color = ArgbColor.FromHashedRgbHex(cell.ColorHex)?.Value,
    };
}
