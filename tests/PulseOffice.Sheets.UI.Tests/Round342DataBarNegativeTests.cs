using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Conditional;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342DataBarNegativeTests
{
    [Fact]
    public void Every_data_bar_preset_draws_negative_values_in_red()
    {
        var gallery = new ConditionalGallery(
            new ConditionalRuleCatalog(), new ConditionalPainting(new PulseOffice.Drawing.ConditionalIcons.ConditionalIconCatalog(), new IconPainter()));

        var bars = gallery.Entries.Where(entry => entry.Template.Visual == ConditionalVisual.DataBar).ToList();

        Assert.NotEmpty(bars);
        Assert.All(bars, entry => Assert.Equal("#FF0000", entry.Template.NegativeBarColorHex));
    }
}
