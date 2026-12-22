using Avalonia.Media;
using PulseOffice.Data.UI;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Embedding;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348DeckThemeObjectsTests
{
    [Fact]
    public void A_chart_on_a_dark_slide_gets_light_ink_and_on_a_white_slide_prints_dark()
    {
        var painter = new ChartContentPainter(new ChartRenderer([]), new PulseOffice.Text.Rich.TextCultures());

        Assert.Same(ChartInk.Print, painter.Ink(new ShapeSurroundings()));
        var dark = painter.Ink(new ShapeSurroundings("#1E293B"));
        Assert.Equal(Colors.White, ((ISolidColorBrush)dark.Text).Color);
    }

    [Fact]
    public void A_quick_table_takes_its_colours_from_the_deck_theme()
    {
        var theme = new Theme { Name = "Dark", Colors = new ColorScheme { Background = 0xFF0F172A, Background2 = 0xFF1E293B, Text = 0xFFF8FAFC, Accent1 = 0xFF38BDF8 } };
        var looks = new DeckTableLooks();
        var table = new DataTableObject
        {
            Id = "t",
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot { Columns = [new DataColumn("A", DataValueKind.Text)], Rows = [[string.Empty]] },
        };

        var styled = looks.Apply(table, looks.Themed(theme), true, new TableBanding());

        var body = styled.CellFormats.Single(format => format.Row == 0).Look!;
        Assert.Equal("#F8FAFC", body.TextHex, ignoreCase: true);
        Assert.Contains(body.FillHex!.ToUpperInvariant(), new[] { "#0F172A", "#1E293B" });
    }
}
