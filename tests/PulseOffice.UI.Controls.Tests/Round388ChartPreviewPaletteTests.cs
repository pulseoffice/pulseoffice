using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round388ChartPreviewPaletteTests
{
    [Fact]
    public Task The_preview_draws_with_the_given_theme_accents() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var accents = new AccentChartPalette([0xFF112233u, 0xFF445566u]);
        var preview = new ChartPreview(new ChartRenderer(), System.Globalization.CultureInfo.InvariantCulture) { Accents = accents };

        Assert.Same(accents, preview.Ink.Palette);
    }, TestContext.Current.CancellationToken);
}
