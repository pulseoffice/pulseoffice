using Avalonia.Controls;
using Xunit;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round368ZoomStepIconTests
{
    [Fact]
    public Task TheZoomStepButtonsShowIconGlyphsNotText() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var slider = new PulseOffice.UI.Controls.Zoom.StatusZoomSlider(new TextCatalog(UiLanguage.English));
        var steps = slider.Children.OfType<Button>().ToList();

        Assert.Equal(2, steps.Count);
        Assert.All(steps, step => Assert.IsType<IconView>(step.Content));
    }, CancellationToken.None);
}
