using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class BatteryD3ColorPromptEnterTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Enter_confirms_the_colour_wherever_the_focus_is() => headless.Session.Dispatch(() =>
    {
        var prompt = new ColorPromptView("#112233", false, new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));
        object? result = null;
        var calls = 0;
        prompt.Completed += (_, value) => { result = value; calls++; };
        var window = new Window { Content = prompt };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        prompt.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        Assert.IsType<PulseOffice.UI.Commands.RibbonColor>(result);
        Assert.Equal(1, calls);
        window.Close();
    }, CancellationToken.None);
}
