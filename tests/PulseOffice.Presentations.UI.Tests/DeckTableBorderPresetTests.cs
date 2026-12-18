using PulseOffice.Document.Borders;
using PulseOffice.Presentations.UI;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckTableBorderPresetTests
{
    private readonly IDeckTableBorders _borders = new DeckTableBorders(new BorderFrameResolver(), new DeckTableLookSeed());

    private static readonly DeckTableBorderTarget Range = new(0, 0, 2, 2);

    [Fact]
    public void All_sets_the_outside_and_inside_lines_with_the_chosen_pen()
    {
        var frame = _borders.Preset(BorderFrame.Empty, Range, "all", "medium", "#FF0000");

        Assert.Equal(6, frame.Positions.Count());
        Assert.Equal(new BorderStroke(BorderDash.Solid, 1.5, "#FF0000"), frame.Stroke(BorderPosition.InsideVertical));
    }

    [Fact]
    public void Thick_bottom_keeps_the_other_sides_and_none_clears_them()
    {
        var start = _borders.Preset(BorderFrame.Empty, Range, "top", "thin", "#000000");
        var thick = _borders.Preset(start, Range, "thickBottom", "thin", "#000000");

        Assert.Equal(2.25, thick.Stroke(BorderPosition.Bottom)!.WidthPoints);
        Assert.True(thick.Has(BorderPosition.Top));
        Assert.True(_borders.Preset(thick, Range, "none", "thin", "#000000").IsEmpty);
    }

    [Fact]
    public void Inside_lines_are_skipped_for_a_single_cell_and_every_preset_is_known()
    {
        Assert.True(_borders.Preset(BorderFrame.Empty, new DeckTableBorderTarget(0, 0, 0, 0), "inside", "thin", "#000000").IsEmpty);
        Assert.All(_borders.Presets.Where(preset => preset != "none"),
            preset => Assert.False(_borders.Preset(BorderFrame.Empty, Range, preset, "thin", "#000000").IsEmpty));
    }
}
