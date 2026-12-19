using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckTableLooksTests
{
    private readonly DeckTableLooks _looks = new();
    private readonly TableStylePresets _presets = new();

    private static DataTableObject Table() => new()
    {
        Id = "t",
        Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
        Snapshot = new DataSnapshot
        {
            Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Text)],
            Rows = [["1", "2"], ["3", "4"]],
        },
    };

    [Fact]
    public void The_applied_style_is_recognised_and_no_other()
    {
        var look = _presets.All[2];
        var styled = _looks.Apply(Table(), look, true, TableBanding.Standard);

        Assert.Equal([look.Key], _presets.All.Where(candidate => _looks.Shows(styled, candidate)).Select(candidate => candidate.Key));
        Assert.DoesNotContain(_presets.All, candidate => _looks.Shows(Table(), candidate));
    }

    [Fact]
    public void A_hand_changed_cell_fill_is_no_longer_the_style()
    {
        var look = _presets.All[2];
        var styled = _looks.Apply(Table(), look, true, TableBanding.Standard);
        var edited = styled with
        {
            CellFormats = [.. styled.CellFormats.Select(format => format.Row == 0 && format.Column == 0 ? format with { Look = format.Look! with { FillHex = "#123456" } } : format)],
        };

        Assert.False(_looks.Shows(edited, look));
    }

    [Fact]
    public void Banded_rows_stay_chosen_with_a_style_that_has_no_band_fill()
    {
        var look = _presets.All.First(candidate => candidate.BandFill is null);

        var styled = _looks.Apply(Table(), look, true, TableBanding.Standard);

        Assert.True(styled.Style.BandedRows);
        Assert.True(_looks.Shows(styled, look));
    }
}
