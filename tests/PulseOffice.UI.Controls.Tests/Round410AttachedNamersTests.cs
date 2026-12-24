using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Accessibility;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round410AttachedNamersTests
{
    [Fact]
    public Task Detaching_the_scroll_bar_namer_leaves_later_sliders_unnamed() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var italian = new TextCatalog(UiLanguage.Italian);
        var names = new ScrollBarAutomationNames(italian);
        string[] translated = [italian["scrollBar.pageUp"], italian["scrollBar.pageDown"], italian["scrollBar.pageLeft"], italian["scrollBar.pageRight"]];
        var attached = names.Attach();
        Assert.Same(attached, names.Attach());
        attached.Dispose();

        var slider = new Slider { Width = 200, Maximum = 100 };
        var window = new Window { Width = 300, Height = 100, Content = slider };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var parts = slider.GetVisualDescendants().OfType<RepeatButton>().Cast<Control>().ToList();
        Assert.All(parts, part => Assert.DoesNotContain(AutomationProperties.GetName(part) ?? string.Empty, translated));
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
