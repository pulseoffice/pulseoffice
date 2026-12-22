using PulseOffice.Foundation.Colors;
using System.Globalization;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;

namespace PulseOffice.Presentations.UI;

public interface IDeckTableLooks
{
    DataTableObject Apply(DataTableObject table, TableLook look, bool headerRow, TableBanding banding);

    bool Shows(DataTableObject table, TableLook look);

    TableLook Themed(Theme theme);
}

public sealed class DeckTableLooks : IDeckTableLooks
{
    public DataTableObject Apply(DataTableObject table, TableLook look, bool headerRow, TableBanding banding)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(banding);
        var style = table.Style.WithBanding(banding);
        var rows = table.Snapshot.Rows.Count;
        var columns = table.Snapshot.Columns.Count;
        var line = new TableBorderLine(Hex(look.BorderColor), look.BorderWidth);
        var headerRule = look.HeaderFill is null ? line with { WidthPoints = look.BorderWidth * 3 } : line;
        var first = headerRow ? TableCellFormat.HeaderRow : 0;
        var formats = new List<TableCellFormat>();
        for (var row = first; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                var header = row < 0;
                var fill = header ? look.HeaderFill
                    : banding.BandsRow(row) || banding.BandsColumn(column) ? look.BandFill ?? look.BodyFill
                    : look.BodyFill;
                var opening = row == first;
                var closing = header || row == rows - 1;
                var align = table.CellFormats.FirstOrDefault(format => format.Row == row && format.Column == column)?.VerticalAlign ?? CellVerticalAlign.Center;
                formats.Add(new TableCellFormat(row, column, align)
                {
                    Look = new TableCellLook
                    {
                        FillHex = fill is { } colour ? Hex(colour) : null,
                        TextHex = (header ? look.HeaderInk : look.BodyInk) is { } ink ? Hex(ink) : null,
                        Bold = header ? look.HeaderBold : banding.Emphasizes(row, column, rows, columns),
                        Top = row == 0 && headerRow ? headerRule : look.InnerLines || opening ? line : null,
                        Bottom = header ? headerRule : look.InnerLines || closing ? line : null,
                        Left = look.InnerLines ? line : null,
                        Right = look.InnerLines ? line : null,
                    },
                });
            }

        return table with
        {
            CellFormats = formats,
            Style = style with
            {
                HeaderRow = headerRow,
                BandedRows = banding.BandedRows,
                Grid = look.InnerLines,
                AccentHex = Hex(look.HeaderFill ?? look.BorderColor),
                OwnLook = true,
            },
        };
    }

    public bool Shows(DataTableObject table, TableLook look)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(look);
        if (!table.Style.OwnLook || table.Style.Grid != look.InnerLines || table.Style.AccentHex != Hex(look.HeaderFill ?? look.BorderColor)) return false;
        var actual = table.CellFormats.ToDictionary(format => (format.Row, format.Column), format => format.Look);
        return Apply(table, look, table.Style.HeaderRow, table.Style.ToBanding()).CellFormats.All(expected =>
            actual.TryGetValue((expected.Row, expected.Column), out var have) && have is not null && expected.Look is { } want
            && have.FillHex == want.FillHex && have.TextHex == want.TextHex && have.Bold == want.Bold
            && have.Top == want.Top && have.Bottom == want.Bottom && have.Left == want.Left && have.Right == want.Right);
    }

    public TableLook Themed(Theme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        var colours = theme.Colors;
        return new TableLook("theme", theme.Name, colours.Accent1, colours.Background, colours.Background2, colours.Background, colours.Text2, 0.75, true)
        {
            BodyInk = colours.Text,
        };
    }

    private string Hex(uint argb) => new ArgbColor(argb).ToHashedHex();
}
