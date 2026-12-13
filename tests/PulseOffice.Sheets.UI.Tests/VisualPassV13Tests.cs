using Avalonia.Media;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.UI.GridParts.Painting;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class VisualPassV13Tests
{
    private readonly WcagColorContrast _contrast = new();

    [Theory]
    [InlineData(PaletteVariant.Light)]
    [InlineData(PaletteVariant.Dark)]
    [InlineData(PaletteVariant.HighContrast)]
    public void Automatic_text_and_links_read_over_any_cell_fill(PaletteVariant variant)
    {
        var ink = new CellInk(_contrast);
        var colours = Palette.Colors(variant);
        var sheet = colours[Palette.Keys.Surface];
        foreach (var fill in Fills())
        {
            Assert.True(_contrast.Ratio(ink.Readable(colours[Palette.Keys.TextPrimary], CellInkOrigin.Automatic, sheet, [fill]), fill) >= CellInk.TextContrast, $"{fill}");
            Assert.True(_contrast.Ratio(ink.Readable(colours[Palette.Keys.Info], CellInkOrigin.Link, sheet, [fill]), fill) >= CellInk.TextContrast, $"{fill}");
        }
    }

    [Fact]
    public void A_chosen_colour_changes_only_on_the_bare_dark_sheet()
    {
        var ink = new CellInk(_contrast);
        var chosen = Color.Parse("#211621");
        var dark = Palette.Colors(PaletteVariant.Dark)[Palette.Keys.Surface];

        Assert.Equal(chosen, ink.Readable(chosen, CellInkOrigin.Chosen, Colors.White, []));
        Assert.Equal(chosen, ink.Readable(chosen, CellInkOrigin.Chosen, dark, [Colors.Yellow]));
        Assert.Equal(Colors.Yellow, ink.Readable(Colors.Yellow, CellInkOrigin.Chosen, dark, []));
        Assert.True(_contrast.Ratio(ink.Readable(chosen, CellInkOrigin.Chosen, dark, []), dark) >= CellInk.TextContrast);
    }

    [Fact]
    public void Filter_values_follow_the_numbers_then_the_texts()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        CellValue[] values = [CellValue.Number(1136), CellValue.Number(15), CellValue.Text("b"), CellValue.Number(-3), CellValue.Number(1502), CellValue.Text("a"), CellValue.Number(15)];
        for (var row = 0; row < values.Length; row++) sheet.SetValue(new CellAddress(row, 0), values[row]);

        var facts = new FilterColumnFactsReader().Read(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(values.Length - 1, 0)), 0, false, null);

        Assert.Equal(["-3", "15", "1136", "1502", "a", "b"], facts.Values.Select(value => value.Value));
    }

    [Fact]
    public void Precedents_of_one_block_are_one_arrow()
    {
        var total = new CellAddress(31, 0);
        var arrows = Enumerable.Range(1, 29).SelectMany(row => new[] { new CellAddress(row, 0), new CellAddress(row, 1) })
            .Append(new CellAddress(5, 4))
            .Select(from => new TraceArrow(from, total, TraceKind.Precedent));

        var runs = new TraceRuns().Group(arrows);

        Assert.Equal([new CellRange(new CellAddress(1, 0), new CellAddress(29, 1)), new CellRange(new CellAddress(5, 4), new CellAddress(5, 4))], runs.Select(run => run.From));
    }

    private static IEnumerable<Color> Fills()
    {
        byte[] steps = [0, 64, 118, 128, 192, 255];
        return from red in steps from green in steps from blue in steps select Color.FromRgb(red, green, blue);
    }
}
