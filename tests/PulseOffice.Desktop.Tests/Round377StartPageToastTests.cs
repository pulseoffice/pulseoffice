using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round377StartPageToastTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_notification_posted_while_the_main_window_is_focused_shows_a_toast_there() => headless.Session.Dispatch(async () =>
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, TestTemp.CreateFolder("toast-377-").FullName);
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var main = provider.GetRequiredService<ShellWindow>();
        main.Show();
        Dispatcher.UIThread.RunJobs();

        provider.GetRequiredService<INotificationCenter>().Post(new Notification("up to date", NotificationSeverity.Success));
        Dispatcher.UIThread.RunJobs();

        var host = main.GetVisualDescendants().OfType<NotificationToastHost>().Single();
        Assert.Equal("up to date", host.Toasts.Single().Entry.Notification.Message);
        main.Close();
    }, CancellationToken.None);
}
