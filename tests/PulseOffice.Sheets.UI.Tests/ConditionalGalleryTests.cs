using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Conditional;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ConditionalGalleryTests
{
    private static readonly ConditionalGallery Gallery = new(new ConditionalRuleCatalog(),
        new ConditionalPainting(new PulseOffice.Drawing.ConditionalIcons.ConditionalIconCatalog(), new PulseOffice.UI.Controls.Shapes.IconPainter()));

    private static readonly CellRange Column = new(new CellAddress(0, 0), new CellAddress(2, 0));

    private static Worksheet Sheet()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Number(10));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Number(20));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Number(40));
        return sheet;
    }

    [Fact]
    public void The_gallery_covers_highlight_ranking_bars_scales_and_icon_sets()
    {
        var visuals = Gallery.Entries.Select(entry => entry.Template.Visual).Distinct().ToList();
        Assert.Equal([ConditionalVisual.Style, ConditionalVisual.DataBar, ConditionalVisual.ColorScale, ConditionalVisual.IconSet], visuals);
        Assert.Contains(Gallery.Entries, entry => entry.Template.Operator == ConditionOperator.DateIs && entry.Need == ConditionalValueNeed.Period);
        Assert.Equal(Gallery.Entries.Count, Gallery.Entries.Select(entry => entry.Key).Distinct().Count());
    }

    [Fact]
    public void Value_rules_start_from_the_selection()
    {
        var sheet = Sheet();
        var greater = Gallery.Build(Gallery.Entry("highlight.greaterThan")!, [Column], sheet);
        var between = Gallery.Build(Gallery.Entry("highlight.between")!, [Column], sheet);
        var equal = Gallery.Build(Gallery.Entry("highlight.equal")!, [Column], sheet);

        Assert.Equal(Column, greater.Range);
        Assert.Equal(["23.33"], greater.Operands);
        Assert.Equal(["20", "30"], between.Operands);
        Assert.Equal(["10"], equal.Operands);
    }

    [Fact]
    public void Rules_without_a_value_need_no_prompt()
    {
        var duplicates = Gallery.Entry("highlight.duplicate")!;
        Assert.Equal(ConditionalValueNeed.None, duplicates.Need);
        Assert.Equal(ConditionOperator.Duplicate, Gallery.Build(duplicates, [Column], Sheet()).Operator);
        Assert.Null(Gallery.Entry("unknown"));
    }
}
