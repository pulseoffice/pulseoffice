using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.UI.Controls.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round349OpaqueMenuTests
{
    [Fact]
    public Task Every_shadowed_card_in_an_opaque_top_level_fills_it_without_corners_or_shadow_room() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var card = new Border { Margin = new Thickness(0, 0, 18, 18), CornerRadius = new CornerRadius(12), BoxShadow = BoxShadows.Parse("2 6 18 -4 #40101828") };
        var window = new Window { Width = 200, Height = 100, Content = card };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        new OpaquePopupSurfaces().Fit(window);

        if (window.ActualTransparencyLevel == WindowTransparencyLevel.None)
        {
            Assert.Equal(default, card.Margin);
            Assert.Equal(default, card.CornerRadius);
            Assert.Equal(0, card.BoxShadow.Count);
            Assert.Contains(OpaquePopupSurfaces.OpaqueClass, window.Classes);
        }
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
