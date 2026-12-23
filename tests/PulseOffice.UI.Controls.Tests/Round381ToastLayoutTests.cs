using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round381ToastLayoutTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task The_action_sits_below_the_message_so_the_text_keeps_the_width() => Session.Dispatch(() =>
    {
        var view = new NotificationToastView(
            new NotificationEntry(1, new Notification("PulseOffice se cerró de forma inesperada la última vez.", NotificationSeverity.Warning, NotificationRemedies.EditMode)),
            new IconCatalog(), new TextCatalog(UiLanguage.Spanish));

        Assert.Equal(1, Grid.GetRow(view.ActionButton!));
        Assert.Equal(0, Grid.GetRow(view.CloseButton));
        Assert.Equal(TextWrapping.Wrap, Assert.IsType<TextBlock>(view.ActionButton!.Content).TextWrapping);
    }, CancellationToken.None);
}
