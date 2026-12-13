using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RibbonTabWidthTests
{
    private static readonly string[] Titles = ["Home", "Inserisci", "Visualizza", "Revisione", "Progettazione", "Transizioni", "Animazioni", "Presentazione", "Sviluppo"];

    [Theory]
    [InlineData(1600)]
    [InlineData(660)]
    [InlineData(300)]
    public Task Every_tab_stays_inside_the_strip(double width) => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var strip = new RibbonTabStrip(DesignTokens.For(InterfaceDensity.Compact));
        var window = new Window { Width = width, Height = 100, Content = new StackPanel { Children = { strip } } };
        window.Show();
        strip.Show([.. Titles.Select(title => new RibbonTab(title, []))], null);
        Dispatcher.UIThread.RunJobs();

        Assert.All(Enumerable.Range(0, Titles.Length), index => Assert.InRange(strip.BoundsOf(index)!.Value.Right, 1, width));
        Assert.False(strip.CanScrollForward);
        Assert.True(strip.ClipToBounds);
        window.Close();
    }, CancellationToken.None);
}
